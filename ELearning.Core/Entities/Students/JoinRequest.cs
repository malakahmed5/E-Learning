using ELearning.Core.Entities.Groups;

namespace ELearning.Core.Entities.Students
{
    public enum JoinRequestStatus
    {
        Pending = 1,
        Approved = 2,
        Rejected = 3,
    }

    // A student who filled the sign-up form on the teacher's link (decision D2.3).
    // Nothing is created until an assistant or the teacher approves it and chooses the group.
    public class JoinRequest : BaseEntity<int>
    {
        public string FullName { get; set; } = default!;
        public string PhoneNumber { get; set; } = default!;
        public string Email { get; set; } = default!;
        public string ParentName { get; set; } = default!;
        public string ParentWhatsApp { get; set; } = default!;
        public bool ParentConsent { get; set; }
        public GradeLevel GradeLevel { get; set; }

        // The group the student asked for (the staff may choose another one of the same grade).
        public int? PreferredGroupId { get; set; }
        public Group? PreferredGroup { get; set; }

        public JoinRequestStatus Status { get; set; } = JoinRequestStatus.Pending;
        public DateTime? DecidedAt { get; set; }
        public int? DecidedByUserId { get; set; }

        // The student made from this request, once approved.
        public int? StudentId { get; set; }
    }
}
