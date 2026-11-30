using ELearning.Core.Entities.Identity;
using ELearning.Core.Entities.Students;

namespace ELearning.Core.Entities.Alerts
{
    public enum AlertKind
    {
        // A student tried to log in from a second device; the account is locked until a device is cleared.
        TwoDeviceLogin = 1,
    }

    // Something the teacher's staff must look at. Shown in the bell at the top of the page,
    // to the teacher and every assistant, until one of them deals with it.
    public class StaffAlert : BaseEntity<int>
    {
        public AlertKind Kind { get; set; }

        public int StudentId { get; set; }
        public Student Student { get; set; } = default!;

        public DateTime? ResolvedAt { get; set; }
        public int? ResolvedByUserId { get; set; }
        public User? ResolvedBy { get; set; }
    }
}
