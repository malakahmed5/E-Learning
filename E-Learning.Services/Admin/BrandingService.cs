using ELearning.Services.Abstraction;
using ELearning.Shared.CommonResponses;
using ELearning.Shared.DTOs.Admin;
using ELearning.Shared.DTOs.Auth;
using ELearningHub.Core.Contracts;
using ELearningHub.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ELearning.Services.Admin
{
    // The teacher's public profile on their own link (decision D1.4): logo, photo, subject and a short bio,
    // and (set by the owner) the teacher's own domain.
    public class BrandingService : IBrandingService
    {
        public const int MaxImageBytes = 1024 * 1024;

        private readonly IHubDbContext _hub;
        private readonly ICurrentUser _currentUser;
        private readonly OwnerAudit _audit;
        private readonly TimeProvider _clock;

        public BrandingService(IHubDbContext hub, ICurrentUser currentUser, OwnerAudit audit, TimeProvider clock)
        {
            _hub = hub;
            _currentUser = currentUser;
            _audit = audit;
            _clock = clock;
        }

        public async Task<TeacherProfileDto> GetMineAsync()
        {
            var tenant = await _hub.Tenants.AsNoTracking().FirstAsync(t => t.Id == _currentUser.TenantId);
            return ToProfile(tenant);
        }

        public async Task<TeacherProfileDto> SaveMineAsync(SaveTeacherProfileRequest request)
        {
            var tenant = await _hub.Tenants.FirstAsync(t => t.Id == _currentUser.TenantId);
            tenant.Subject = string.IsNullOrWhiteSpace(request.Subject) ? null : request.Subject.Trim();
            tenant.Bio = string.IsNullOrWhiteSpace(request.Bio) ? null : request.Bio.Trim();
            await _hub.SaveChangesAsync();
            return ToProfile(tenant);
        }

        // Only real PNG, JPEG or WebP files are kept: the type is read from the file itself, not from its name.
        public async Task<Result<TeacherProfileDto>> SaveImageAsync(string kindName, byte[] data)
        {
            if (!TryKind(kindName, out var kind))
                return BrandingErrors.ImageNotFound;

            if (data.Length == 0 || data.Length > MaxImageBytes)
                return BrandingErrors.ImageTooLarge;

            var contentType = DetectImageType(data);
            if (contentType is null)
                return BrandingErrors.ImageType;

            var tenant = await _hub.Tenants.FirstAsync(t => t.Id == _currentUser.TenantId);
            var image = await _hub.TenantImages.FirstOrDefaultAsync(i => i.TenantId == tenant.Id && i.Kind == kind);
            if (image is null)
            {
                image = new TenantImage { TenantId = tenant.Id, Kind = kind };
                _hub.TenantImages.Add(image);
            }
            image.ContentType = contentType;
            image.Data = data;
            image.UpdatedAt = _clock.GetUtcNow().UtcDateTime;

            // The version in the address makes browsers fetch the new picture at once.
            var url = $"/api/public/teachers/{tenant.Slug}/images/{kind.ToString().ToLowerInvariant()}?v={image.UpdatedAt.Ticks}";
            if (kind == TenantImageKind.Logo) tenant.LogoUrl = url; else tenant.PhotoUrl = url;

            await _hub.SaveChangesAsync();
            return ToProfile(tenant);
        }

        public async Task<Result<TeacherProfileDto>> RemoveImageAsync(string kindName)
        {
            if (!TryKind(kindName, out var kind))
                return BrandingErrors.ImageNotFound;

            var tenant = await _hub.Tenants.FirstAsync(t => t.Id == _currentUser.TenantId);
            var image = await _hub.TenantImages.FirstOrDefaultAsync(i => i.TenantId == tenant.Id && i.Kind == kind);
            if (image is not null)
                _hub.TenantImages.Remove(image);
            if (kind == TenantImageKind.Logo) tenant.LogoUrl = null; else tenant.PhotoUrl = null;
            await _hub.SaveChangesAsync();
            return ToProfile(tenant);
        }

        public async Task<Result<TeacherImageFile>> GetImageAsync(string slug, string kindName)
        {
            if (!TryKind(kindName, out var kind))
                return BrandingErrors.ImageNotFound;

            var normalized = slug.Trim().ToLowerInvariant();
            var image = await _hub.TenantImages.AsNoTracking()
                .FirstOrDefaultAsync(i => i.Tenant.Slug == normalized && i.Tenant.IsActive && i.Kind == kind);
            if (image is null)
                return BrandingErrors.ImageNotFound;
            return new TeacherImageFile { ContentType = image.ContentType, Data = image.Data };
        }

        // The website opened on a teacher's own domain asks which teacher it is.
        public async Task<Result<TenantBrandingDto>> FindByDomainAsync(string host)
        {
            var domain = NormalizeDomain(host);
            var branding = await _hub.Tenants.AsNoTracking()
                .Where(t => t.CustomDomain == domain && t.IsActive)
                .Select(t => new TenantBrandingDto { Slug = t.Slug, DisplayName = t.DisplayName, LogoUrl = t.LogoUrl, PhotoUrl = t.PhotoUrl, Subject = t.Subject, Bio = t.Bio })
                .FirstOrDefaultAsync();
            if (branding is null)
                return Error.NotFound("Tenant.NotFound", "This teacher was not found.");
            return branding;
        }

        // Owner: set or remove a teacher's own domain.
        public async Task<Result> SetCustomDomainAsync(int tenantId, SetCustomDomainRequest request)
        {
            var tenant = await _hub.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant is null)
                return Error.NotFound("Tenant.NotFound", "This teacher was not found.");

            var domain = string.IsNullOrWhiteSpace(request.CustomDomain) ? null : NormalizeDomain(request.CustomDomain);
            if (domain is not null && await _hub.Tenants.AnyAsync(t => t.CustomDomain == domain && t.Id != tenantId))
                return BrandingErrors.DomainTaken;

            tenant.CustomDomain = domain;
            _audit.Add("TeacherDomainSet", nameof(Tenant), tenantId, new { domain });
            await _hub.SaveChangesAsync();
            return Result.Ok();
        }

        private static bool TryKind(string name, out TenantImageKind kind)
        {
            return Enum.TryParse(name, ignoreCase: true, out kind) && Enum.IsDefined(kind);
        }

        // Public so the unit tests can check it: "WWW.Mr-Ahmed.com:443" becomes "mr-ahmed.com".
        public static string NormalizeDomain(string host)
        {
            var domain = host.Trim().ToLowerInvariant();
            var colon = domain.IndexOf(':');
            if (colon >= 0) domain = domain[..colon];
            return domain.StartsWith("www.") ? domain[4..] : domain;
        }

        // Public so the unit tests can check it: reads the first bytes, never trusts the file name.
        public static string? DetectImageType(byte[] data)
        {
            if (data.Length > 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                return "image/png";
            if (data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return "image/jpeg";
            if (data.Length > 12 && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46
                && data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
                return "image/webp";
            return null;
        }

        private static TeacherProfileDto ToProfile(Tenant tenant)
        {
            return new TeacherProfileDto
            {
                Slug = tenant.Slug,
                DisplayName = tenant.DisplayName,
                Subject = tenant.Subject,
                Bio = tenant.Bio,
                LogoUrl = tenant.LogoUrl,
                PhotoUrl = tenant.PhotoUrl,
                CustomDomain = tenant.CustomDomain,
            };
        }
    }

    public static class BrandingErrors
    {
        public static Error ImageTooLarge => Error.Validation("Branding.ImageTooLarge", "The picture must be smaller than 1 MB.");
        public static Error ImageType => Error.Validation("Branding.ImageType", "Only PNG, JPEG or WebP pictures are accepted.");
        public static Error ImageNotFound => Error.NotFound("Branding.ImageNotFound", "There is no picture.");
        public static Error DomainTaken => Error.Conflict("Branding.DomainTaken", "Another teacher already uses this domain.");
    }
}
