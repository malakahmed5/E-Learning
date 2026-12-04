namespace ELearning.Shared.DTOs.Alerts
{
    public class StaffAlertDto
    {
        public int Id { get; set; }

        // "TwoDeviceLogin": a student tried a second device and is locked until a device is cleared.
        public string Kind { get; set; } = default!;

        public int StudentId { get; set; }
        public string StudentName { get; set; } = default!;
        public string StudentPhone { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public DateTime CreatedAt { get; set; }
    }
}
