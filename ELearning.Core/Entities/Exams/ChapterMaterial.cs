namespace ELearning.Core.Entities.Exams
{
    // Module 6 (docs/13: A9, docs/12: E3): the teacher's own material for a chapter (a PDF booklet).
    // The AI writes questions from it, and later the chatbot answers from it. One file per chapter.
    public class ChapterMaterial : BaseEntity<int>
    {
        public int ChapterId { get; set; }
        public Chapter Chapter { get; set; } = default!;

        public string FileName { get; set; } = default!;
        public byte[] Data { get; set; } = default!;
        public int SizeBytes { get; set; }
    }
}
