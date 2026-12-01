using System.ComponentModel.DataAnnotations;

namespace ELearning.Shared.DTOs.Points
{
    // Module 7 (docs/14): points, leaderboards and the teacher's analytics.

    public class PointsSettingsDto
    {
        [Range(0, 100)]
        public int AttendancePoints { get; set; }
        [Range(0, 100)]
        public int HomeworkOnTimePoints { get; set; }
        [Range(0, 100)]
        public int HomeworkMarkPoints { get; set; }
        [Range(0, 1000)]
        public int ExamMarkPoints { get; set; }

        [Range(1, 20)]
        public int FollowUpAbsencesInARow { get; set; }
        [Range(1, 20)]
        public int FollowUpMissedHomeworks { get; set; }
        [Range(1, 100)]
        public int FollowUpGradePercent { get; set; }
    }

    public class LeaderEntryDto
    {
        public int Rank { get; set; }
        public int StudentId { get; set; }
        public string StudentName { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public decimal Points { get; set; }
    }

    public class GroupLeadersDto
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = default!;
        public List<LeaderEntryDto> Top { get; set; } = [];
    }

    public class MyPlaceDto
    {
        public int Rank { get; set; }
        public int Of { get; set; }
        public decimal Points { get; set; }
        public int GroupRank { get; set; }
        public int GroupOf { get; set; }
    }

    public class LeaderboardDto
    {
        // "Month" or "Term".
        public string Period { get; set; } = default!;
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public int GradeLevel { get; set; }
        // P5: the top 10 of the year across all the teacher's groups, and the top 3 of each group.
        public List<LeaderEntryDto> Top { get; set; } = [];
        public List<GroupLeadersDto> Groups { get; set; } = [];
        // P7: the student's own place (students only).
        public MyPlaceDto? Me { get; set; }
    }

    // ---------- Analytics (P8, P9) ----------

    public class GroupAttendanceDto
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = default!;
        public int Lessons { get; set; }
        public int Present { get; set; }
        public int Late { get; set; }
        public int Absent { get; set; }
        public int MadeUp { get; set; }
        // Attended (present, late, made up) of all recorded, as a percentage.
        public int Rate { get; set; }
    }

    public class StudentCountDto
    {
        public int StudentId { get; set; }
        public string StudentName { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        public int Count { get; set; }
    }

    public class GroupMoneyDto
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = default!;
        public int Students { get; set; }
        public int Paid { get; set; }
        public int Unpaid { get; set; }
    }

    public class GroupGradesDto
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; } = default!;
        public int? HomeworkAverage { get; set; }
        public int? ExamAverage { get; set; }
    }

    public class WeakQuestionDto
    {
        public int QuestionId { get; set; }
        public string Text { get; set; } = default!;
        public string? ChapterName { get; set; }
        public string? TopicName { get; set; }
        public int Answers { get; set; }
        // Average share of the marks, as a percentage.
        public int Rate { get; set; }
    }

    public class WeakTopicDto
    {
        public string Name { get; set; } = default!;
        public int Answers { get; set; }
        public int Rate { get; set; }
    }

    public class FollowUpDto
    {
        public int StudentId { get; set; }
        public string StudentName { get; set; } = default!;
        public string GroupName { get; set; } = default!;
        // How many lessons in a row (0 when not a reason).
        public int AbsencesInARow { get; set; }
        public int MissedHomeworks { get; set; }
        public bool GradesDropped { get; set; }
    }

    public class AnalyticsDto
    {
        // The first day of the month shown.
        public DateOnly Month { get; set; }
        // "PerMonth" or "PerLesson".
        public string? PaymentMode { get; set; }
        public List<GroupAttendanceDto> Attendance { get; set; } = [];
        public List<StudentCountDto> MostAbsent { get; set; } = [];
        public List<GroupMoneyDto> Money { get; set; } = [];
        public List<StudentCountDto> Unpaid { get; set; } = [];
        public List<GroupGradesDto> Grades { get; set; } = [];
        public List<WeakQuestionDto> WeakQuestions { get; set; } = [];
        public List<WeakTopicDto> WeakTopics { get; set; } = [];
        public List<FollowUpDto> FollowUp { get; set; } = [];
    }
}
