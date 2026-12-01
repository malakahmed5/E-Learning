using ELearning.Services.Abstraction;
using ELearning.Shared.DTOs.Points;
using ELearning.Shared.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Presentation.Controllers.Teaching
{
    // Module 7 (docs/14: P2–P7): leaderboards for the staff, and the teacher's point values.
    [Authorize(Roles = AppRoles.Staff)]
    [Route("api/points")]
    public class PointsController : ApiBaseController
    {
        private readonly IPointsService _points;

        public PointsController(IPointsService points)
        {
            _points = points;
        }

        // period = "month" (default) or "term".
        [HttpGet("leaderboard")]
        public async Task<ActionResult<LeaderboardDto>> Leaderboard([FromQuery] int gradeLevel, [FromQuery] string? period)
        {
            return HandleResult(await _points.LeaderboardAsync(gradeLevel, string.Equals(period, "term", StringComparison.OrdinalIgnoreCase)));
        }

        [HttpGet("settings")]
        public async Task<ActionResult<PointsSettingsDto>> Settings()
        {
            return Ok(await _points.GetSettingsAsync());
        }

        [HttpPut("settings")]
        [Authorize(Roles = AppRoles.Teacher)]
        public async Task<ActionResult<PointsSettingsDto>> SetSettings(PointsSettingsDto request)
        {
            return Ok(await _points.SetSettingsAsync(request));
        }
    }

    // P4, P7: the student sees the top lists of their year and their own place.
    [Authorize(Roles = AppRoles.Student)]
    [Route("api/my/points")]
    public class MyPointsController : ApiBaseController
    {
        private readonly IPointsService _points;

        public MyPointsController(IPointsService points)
        {
            _points = points;
        }

        [HttpGet]
        public async Task<ActionResult<LeaderboardDto>> Leaderboard([FromQuery] string? period)
        {
            return HandleResult(await _points.MyLeaderboardAsync(string.Equals(period, "term", StringComparison.OrdinalIgnoreCase)));
        }
    }

    // P8, P9: the teacher's month at a glance. Teacher only: it shows money.
    [Authorize(Roles = AppRoles.Teacher)]
    [Route("api/analytics")]
    public class AnalyticsController : ApiBaseController
    {
        private readonly IAnalyticsService _analytics;

        public AnalyticsController(IAnalyticsService analytics)
        {
            _analytics = analytics;
        }

        // month = "2026-12" (default: this month).
        [HttpGet]
        public async Task<ActionResult<AnalyticsDto>> Get([FromQuery] string? month)
        {
            DateOnly? first = null;
            if (!string.IsNullOrWhiteSpace(month))
            {
                if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var parsed))
                    return BadRequest();
                first = parsed;
            }
            return Ok(await _analytics.GetAsync(first));
        }
    }
}
