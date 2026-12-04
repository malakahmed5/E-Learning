namespace ELearningHub.Core.Entities
{
    // The single device a student account is bound to. AccountId is the primary key => one row per account.
    public class AccountDevice
    {
        public int AccountId { get; set; }
        public Account Account { get; set; } = default!;

        public string DeviceId { get; set; } = default!;
        public DateTime BoundAt { get; set; }

        // Set when someone tried to log in from a second device. The account is then locked on every device
        // until an assistant clears the device (and the next login links the new one).
        public DateTime? BlockedAt { get; set; }
    }

    // One row each time an account's device is unbound (history only; there is no limit). CreatedAt is the reset time.
    public class DeviceReset : HubEntity
    {
        public int AccountId { get; set; }
        public Account Account { get; set; } = default!;

        // The school term of the reset, when one covers the date.
        public int? AcademicTermId { get; set; }
        public AcademicTerm? AcademicTerm { get; set; }

        // Which teacher's staff did it, and who.
        public int ResetInTenantId { get; set; }
        public Tenant ResetInTenant { get; set; } = default!;

        public int ResetByAccountId { get; set; }
        public Account ResetByAccount { get; set; } = default!;
    }
}
