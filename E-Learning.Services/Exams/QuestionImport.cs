using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ELearning.Shared.DTOs.Exams;

namespace ELearning.Services.Exams
{
    // E2: questions written in Word or Excel and brought into the bank in one go.
    // Reads .xlsx, .csv, .docx and .txt without any extra library (xlsx and docx are zip files of XML).
    // Nothing here touches the database: the bank service checks chapters and topics and saves.
    public static class QuestionImport
    {
        public const int MaxFileBytes = 5 * 1024 * 1024;
        public const int MaxQuestions = 300;

        // One question read from the file, before the bank checks it.
        public class RawQuestion
        {
            // The Excel row or the Word line where the question starts.
            public int Row { get; set; }
            public string? TypeText { get; set; }
            public string Text { get; set; } = "";
            public List<string> Choices { get; set; } = [];
            // Index of the choice marked with * in Word (0-based).
            public int? StarredChoice { get; set; }
            public string? Answer { get; set; }
            public string? ModelAnswer { get; set; }
            public string? DifficultyText { get; set; }
            public string? PointsText { get; set; }
            public string? Topic { get; set; }
        }

        public enum FileKind { Unknown, Excel, Csv, Word, Text }

        public static FileKind KindOf(string fileName, byte[] data)
        {
            if (data.Length > 4 && data[0] == 'P' && data[1] == 'K')
            {
                try
                {
                    using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
                    if (zip.GetEntry("word/document.xml") is not null)
                        return FileKind.Word;
                    if (zip.GetEntry("xl/workbook.xml") is not null)
                        return FileKind.Excel;
                }
                catch (InvalidDataException)
                {
                    return FileKind.Unknown;
                }
                return FileKind.Unknown;
            }
            var extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
            return extension switch
            {
                ".csv" => FileKind.Csv,
                ".txt" => FileKind.Text,
                _ => FileKind.Unknown,
            };
        }

        // Returns null when the file cannot be read at all.
        public static List<RawQuestion>? Read(string fileName, byte[] data)
        {
            try
            {
                return KindOf(fileName, data) switch
                {
                    FileKind.Excel => FromRows(ReadXlsx(data)),
                    FileKind.Csv => FromRows(ReadCsv(DecodeText(data))),
                    FileKind.Word => FromLines(ReadDocx(data)),
                    FileKind.Text => FromLines(DecodeText(data).Split('\n').Select(l => new Line(l.TrimEnd('\r'), false)).ToList()),
                    _ => null,
                };
            }
            catch (Exception exception) when (exception is InvalidDataException or System.Xml.XmlException or IOException)
            {
                return null;
            }
        }

        // ---------- Turning a raw question into a bank request ----------

        public class Converted
        {
            public SaveQuestionRequest? Request { get; set; }
            public string? Topic { get; set; }
            public List<string> Problems { get; set; } = [];
        }

        // Problems are short codes; the website shows them in the teacher's language.
        public static Converted Convert(RawQuestion raw, int chapterId, Difficulty defaultDifficulty, int defaultPoints)
        {
            var result = new Converted { Topic = string.IsNullOrWhiteSpace(raw.Topic) ? null : raw.Topic.Trim() };
            var problems = result.Problems;

            var text = raw.Text.Trim();
            if (text.Length < 2)
                problems.Add("TextMissing");
            else if (text.Length > 4000)
                problems.Add("TextTooLong");

            var choices = raw.Choices.Select(c => c.Trim()).Where(c => c.Length > 0).ToList();
            var answer = raw.Answer?.Trim();

            QuestionKind? type = ParseType(raw.TypeText);
            if (raw.TypeText is not null && !string.IsNullOrWhiteSpace(raw.TypeText) && type is null)
            {
                problems.Add("TypeUnknown");
            }
            type ??= choices.Count > 0 ? QuestionKind.MultipleChoice
                : ParseTrueFalse(answer) is not null ? QuestionKind.TrueFalse
                : QuestionKind.Written;

            var difficulty = defaultDifficulty;
            if (!string.IsNullOrWhiteSpace(raw.DifficultyText))
            {
                var parsed = ParseDifficulty(raw.DifficultyText);
                if (parsed is null)
                    problems.Add("DifficultyUnknown");
                else
                    difficulty = parsed.Value;
            }

            var points = defaultPoints;
            if (!string.IsNullOrWhiteSpace(raw.PointsText))
            {
                var digits = ToLatinDigits(raw.PointsText.Trim());
                if (decimal.TryParse(digits, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) && value == Math.Floor(value) && value is >= 1 and <= 100)
                    points = (int)value;
                else
                    problems.Add("PointsInvalid");
            }

            var request = new SaveQuestionRequest
            {
                ChapterId = chapterId,
                Type = type.Value,
                Difficulty = difficulty,
                Text = text,
                Points = points,
            };

            switch (type.Value)
            {
                case QuestionKind.MultipleChoice:
                    if (choices.Count < 2 || choices.Count > 6)
                    {
                        problems.Add("ChoicesCount");
                        break;
                    }
                    var correct = raw.StarredChoice is not null && raw.StarredChoice < choices.Count
                        ? raw.StarredChoice
                        : ParseChoice(answer, choices);
                    if (correct is null)
                    {
                        problems.Add(string.IsNullOrWhiteSpace(answer) ? "AnswerMissing" : "AnswerNotAChoice");
                        break;
                    }
                    if (choices.Any(c => c.Length > 1000))
                        problems.Add("TextTooLong");
                    if (choices.Distinct(StringComparer.OrdinalIgnoreCase).Count() != choices.Count)
                        problems.Add("ChoicesRepeated");
                    request.Choices = choices.Select((c, index) => new QuestionChoiceDto { Text = c, IsCorrect = index == correct }).ToList();
                    break;
                case QuestionKind.TrueFalse:
                    request.CorrectAnswer = ParseTrueFalse(answer);
                    if (request.CorrectAnswer is null)
                        problems.Add(string.IsNullOrWhiteSpace(answer) ? "AnswerMissing" : "TrueFalseAnswer");
                    break;
                default:
                    // Written and photo: the model answer may be under "الإجابة النموذجية" or just "الإجابة".
                    var model = !string.IsNullOrWhiteSpace(raw.ModelAnswer) ? raw.ModelAnswer.Trim() : answer;
                    if (model is { Length: > 4000 })
                        problems.Add("TextTooLong");
                    request.ModelAnswer = string.IsNullOrWhiteSpace(model) ? null : model;
                    break;
            }

            result.Request = problems.Count == 0 ? request : null;
            return result;
        }

        public static QuestionKind? ParseType(string? value)
        {
            var text = Normalize(value);
            if (text.Length == 0)
                return null;
            if (text is "1" or "mcq" or "multiple choice" or "choice" or "choose" || text.Contains("اختيار") || text.Contains("متعدد") || text.Contains("اختر"))
                return QuestionKind.MultipleChoice;
            if (text is "2" or "tf" or "true/false" or "true false" or "true or false" || text.Contains("صح") || text.Contains("صواب"))
                return QuestionKind.TrueFalse;
            if (text is "4" or "photo" or "image" || text.Contains("صوره") || text.Contains("تصوير"))
                return QuestionKind.Photo;
            if (text is "3" or "written" or "essay" or "text" || text.Contains("مقال") || text.Contains("كتاب") || text.Contains("اكمل") || text.Contains("علل") || text.Contains("مكتوب"))
                return QuestionKind.Written;
            return null;
        }

        public static bool? ParseTrueFalse(string? value)
        {
            var text = Normalize(value);
            if (text is "صح" or "صحيح" or "صواب" or "true" or "t" or "yes" or "✓" or "✔" or "√" or "نعم")
                return true;
            if (text is "غلط" or "خطا" or "خاطئ" or "خاطيء" or "false" or "f" or "no" or "✗" or "✘" or "×" or "x" or "لا")
                return false;
            return null;
        }

        public static Difficulty? ParseDifficulty(string? value)
        {
            var text = Normalize(value);
            if (text is "1" or "easy" || text.Contains("سهل"))
                return Difficulty.Easy;
            if (text is "2" or "medium" || text.Contains("متوسط"))
                return Difficulty.Medium;
            if (text is "3" or "hard" || text.Contains("صعب"))
                return Difficulty.Hard;
            return null;
        }

        private static readonly string[][] LetterNames =
        [
            ["ا", "a"], ["ب", "b"], ["ج", "c"], ["د", "d"], ["ه", "e"], ["و", "f"],
        ];

        // "2", "ب", "b" or the text of a choice → its index (0-based).
        public static int? ParseChoice(string? value, IReadOnlyList<string> choices)
        {
            var text = Normalize(value);
            if (text.Length == 0)
                return null;
            text = text.Trim('(', ')', '.', '-', ' ');
            // "ب) 4 أمبير": the letter before the bracket.
            var marked = Regex.Match(text, @"^([^\s\)\-\.:]{1,2})\s*[\)\-\.:]");
            if (marked.Success && text.Length > marked.Length)
                text = marked.Groups[1].Value;
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                return number >= 1 && number <= choices.Count ? number - 1 : null;
            for (var index = 0; index < LetterNames.Length && index < choices.Count; index++)
            {
                if (LetterNames[index].Contains(text))
                    return index;
            }
            for (var index = 0; index < choices.Count; index++)
            {
                if (Normalize(choices[index]) == text)
                    return index;
            }
            return null;
        }

        // Lower case, Latin digits, and the Arabic letters people type in different ways made the same
        // (أ/إ/آ → ا, ة → ه, ى → ي, هـ → ه), with no tatweel.
        public static string Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "";
            var builder = new StringBuilder();
            foreach (var character in ToLatinDigits(value.Trim().ToLowerInvariant()))
            {
                builder.Append(character switch
                {
                    'أ' or 'إ' or 'آ' => 'ا',
                    'ة' => 'ه',
                    'ى' => 'ي',
                    'ـ' => '\0',
                    _ => character,
                });
            }
            return builder.ToString().Replace("\0", "").Trim();
        }

        public static string ToLatinDigits(string value)
        {
            var builder = new StringBuilder(value.Length);
            foreach (var character in value)
            {
                if (character >= '٠' && character <= '٩')
                    builder.Append((char)('0' + (character - '٠')));
                else if (character >= '۰' && character <= '۹')
                    builder.Append((char)('0' + (character - '۰')));
                else
                    builder.Append(character);
            }
            return builder.ToString();
        }

        // ---------- Excel / CSV: one question per row ----------
        // Columns: النوع | السؤال | الاختيار 1..6 | الإجابة الصحيحة | الإجابة النموذجية | الصعوبة | الدرجة | الموضوع

        public static readonly string[] Columns =
        [
            "النوع", "السؤال", "الاختيار 1", "الاختيار 2", "الاختيار 3", "الاختيار 4", "الاختيار 5", "الاختيار 6",
            "الإجابة الصحيحة", "الإجابة النموذجية", "الصعوبة", "الدرجة", "الموضوع",
        ];

        public static List<RawQuestion> FromRows(List<(int Row, string[] Cells)> rows)
        {
            var questions = new List<RawQuestion>();
            foreach (var (row, cells) in rows)
            {
                string Cell(int index) => index < cells.Length ? cells[index].Trim() : "";
                if (cells.All(string.IsNullOrWhiteSpace))
                    continue;
                // The title row of the template (or any row that repeats the titles).
                if (Normalize(Cell(0)) == Normalize(Columns[0]) || Normalize(Cell(1)) == Normalize(Columns[1]))
                    continue;
                questions.Add(new RawQuestion
                {
                    Row = row,
                    TypeText = Cell(0),
                    Text = Cell(1),
                    Choices = Enumerable.Range(2, 6).Select(Cell).Where(c => c.Length > 0).ToList(),
                    Answer = Cell(8),
                    ModelAnswer = Cell(9),
                    DifficultyText = Cell(10),
                    PointsText = Cell(11),
                    Topic = Cell(12),
                });
            }
            return questions;
        }

        public static List<(int Row, string[] Cells)> ReadXlsx(byte[] data)
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
            XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

            var shared = new List<string>();
            var sharedEntry = zip.GetEntry("xl/sharedStrings.xml");
            if (sharedEntry is not null)
            {
                var document = LoadXml(sharedEntry);
                shared = document.Root!.Elements(main + "si").Select(si => string.Concat(si.Descendants(main + "t").Where(t => t.Parent?.Name != main + "rPh").Select(t => t.Value))).ToList();
            }

            // The first sheet of the workbook (by its order in workbook.xml, not by file name).
            var sheetPath = "xl/worksheets/sheet1.xml";
            var workbook = LoadXml(zip.GetEntry("xl/workbook.xml")!);
            var firstSheetId = workbook.Root!.Element(main + "sheets")?.Elements(main + "sheet").FirstOrDefault()?.Attribute(relations + "id")?.Value;
            var workbookRels = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (firstSheetId is not null && workbookRels is not null)
            {
                XNamespace package = "http://schemas.openxmlformats.org/package/2006/relationships";
                var target = LoadXml(workbookRels).Root!.Elements(package + "Relationship").FirstOrDefault(r => r.Attribute("Id")?.Value == firstSheetId)?.Attribute("Target")?.Value;
                if (target is not null)
                    sheetPath = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
            }
            var sheetEntry = zip.GetEntry(sheetPath) ?? zip.Entries.FirstOrDefault(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal) && e.FullName.EndsWith(".xml", StringComparison.Ordinal));
            if (sheetEntry is null)
                return [];

            var rows = new List<(int, string[])>();
            var sheet = LoadXml(sheetEntry);
            var rowNumber = 0;
            foreach (var row in sheet.Descendants(main + "row"))
            {
                rowNumber = int.TryParse(row.Attribute("r")?.Value, out var r) ? r : rowNumber + 1;
                var cells = new string[Columns.Length];
                Array.Fill(cells, "");
                var column = -1;
                foreach (var cell in row.Elements(main + "c"))
                {
                    var reference = cell.Attribute("r")?.Value;
                    column = reference is null ? column + 1 : ColumnIndex(reference);
                    if (column < 0 || column >= cells.Length)
                        continue;
                    var type = cell.Attribute("t")?.Value;
                    var value = cell.Element(main + "v")?.Value ?? "";
                    cells[column] = type switch
                    {
                        "s" => int.TryParse(value, out var index) && index < shared.Count ? shared[index] : "",
                        "inlineStr" => string.Concat(cell.Descendants(main + "t").Select(t => t.Value)),
                        "b" => value == "1" ? "TRUE" : "FALSE",
                        _ => value,
                    };
                }
                rows.Add((rowNumber, cells));
                if (rows.Count > MaxQuestions * 2)
                    break;
            }
            return rows;
        }

        private static int ColumnIndex(string reference)
        {
            var index = 0;
            foreach (var character in reference)
            {
                if (character < 'A' || character > 'Z')
                    break;
                index = index * 26 + (character - 'A' + 1);
            }
            return index - 1;
        }

        public static List<(int Row, string[] Cells)> ReadCsv(string text)
        {
            var rows = new List<(int, string[])>();
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n');
            // Excel in Arabic often saves with ";" or a tab instead of ",": take the one the title row uses most.
            var firstLine = lines.Split('\n').FirstOrDefault() ?? "";
            var separator = new[] { ',', ';', '\t' }.OrderByDescending(s => firstLine.Count(c => c == s)).First();

            var cells = new List<string>();
            var cell = new StringBuilder();
            var quoted = false;
            var row = 1;
            var rowStart = 1;
            for (var index = 0; index < lines.Length; index++)
            {
                var character = lines[index];
                if (quoted)
                {
                    if (character == '"' && index + 1 < lines.Length && lines[index + 1] == '"')
                    {
                        cell.Append('"');
                        index++;
                    }
                    else if (character == '"')
                        quoted = false;
                    else
                    {
                        if (character == '\n')
                            row++;
                        cell.Append(character);
                    }
                }
                else if (character == '"' && cell.Length == 0)
                    quoted = true;
                else if (character == separator)
                {
                    cells.Add(cell.ToString());
                    cell.Clear();
                }
                else if (character == '\n')
                {
                    cells.Add(cell.ToString());
                    cell.Clear();
                    rows.Add((rowStart, cells.ToArray()));
                    cells.Clear();
                    row++;
                    rowStart = row;
                }
                else
                    cell.Append(character);
            }
            if (cell.Length > 0 || cells.Count > 0)
            {
                cells.Add(cell.ToString());
                rows.Add((rowStart, cells.ToArray()));
            }
            return rows;
        }

        // UTF-8 (with or without the mark at the start); otherwise the Arabic Windows code page that Excel uses for "CSV".
        public static string DecodeText(byte[] data)
        {
            try
            {
                var text = new UTF8Encoding(false, true).GetString(data);
                return text.TrimStart('﻿');
            }
            catch (DecoderFallbackException)
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                return Encoding.GetEncoding(1256).GetString(data);
            }
        }

        // ---------- Word / text: questions written one after the other ----------
        //   1) لو الجهد 12 فولت والمقاومة 3 أوم، التيار =
        //   أ) 2 أمبير
        //   ب) 4 أمبير        (or *ب) to mark the right one)
        //   الإجابة: ب
        //   الصعوبة: سهل        الدرجة: 2        الموضوع: قانون أوم   (all optional)

        public record Line(string Text, bool IsListItem);

        private static readonly Regex QuestionStart = new(@"^\s*(?:(?:س|سؤال|q|question)\s*[0-9٠-٩]*\s*[:：\-\.\)]|\(?[0-9٠-٩]{1,3}\s*[\)\-\.:／/]|[0-9٠-٩]{1,3}\s*$)\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ChoiceLine = new(@"^\s*(\*)?\s*\(?\s*(أ|ا|إ|ب|ج|د|هـ|ه|و|[a-fA-F])\s*[\)\-\.:／/]\s*(\*)?\s*(.+)$", RegexOptions.Compiled);
        private static readonly Regex KeyLine = new(@"^\s*(الإجابة النموذجية|الاجابة النموذجية|الإجابة الصحيحة|الاجابة الصحيحة|الإجابة|الاجابة|الحل|الجواب|الصعوبة|المستوى|الدرجة|الدرجات|النوع|الموضوع|model answer|answer|difficulty|level|points|marks|type|topic)\s*[:：]\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex StarredList = new(@"^\s*\*\s*(.+)$", RegexOptions.Compiled);

        public static List<RawQuestion> FromLines(List<Line> lines)
        {
            // Questions start at a numbered line ("1)", "س 2:") or after an empty line.
            var blocks = new List<(int Start, List<Line> Lines, bool Numbered)>();
            List<Line>? current = null;
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index] with { Text = lines[index].Text.Replace(' ', ' ').Trim() };
                if (line.Text.Length == 0)
                {
                    current = null;
                    continue;
                }
                var numbered = QuestionStart.IsMatch(line.Text) && !KeyLine.IsMatch(line.Text);
                if (current is null || numbered)
                {
                    current = [];
                    blocks.Add((index + 1, current, numbered));
                }
                current.Add(line);
            }

            // When the teacher numbers the questions, text that is not numbered (a title, a note) is left out.
            var anyNumbered = blocks.Any(b => b.Numbered);
            var questions = new List<RawQuestion>();
            foreach (var (start, blockLines, numbered) in blocks)
            {
                var question = ReadBlock(start, blockLines, numbered);
                if (anyNumbered && !numbered && question.Choices.Count == 0 && question.Answer is null && question.ModelAnswer is null)
                    continue;
                questions.Add(question);
                if (questions.Count > MaxQuestions)
                    break;
            }
            return questions;
        }

        private static RawQuestion ReadBlock(int start, List<Line> lines, bool numbered)
        {
            var question = new RawQuestion { Row = start };
            var text = new StringBuilder();
            var first = true;
            foreach (var line in lines)
            {
                var value = line.Text;
                if (first && numbered)
                    value = QuestionStart.Replace(value, "", 1).Trim();

                var key = KeyLine.Match(value);
                if (key.Success)
                {
                    var name = Normalize(key.Groups[1].Value);
                    var content = key.Groups[2].Value.Trim();
                    if (name.Contains("نموذج") || name == "model answer")
                        question.ModelAnswer = content;
                    else if (name.Contains("صعوب") || name.Contains("مستوي") || name is "difficulty" or "level")
                        question.DifficultyText = content;
                    else if (name.Contains("درج") || name is "points" or "marks")
                        question.PointsText = content;
                    else if (name.Contains("نوع") || name == "type")
                        question.TypeText = content;
                    else if (name.Contains("موضوع") || name == "topic")
                        question.Topic = content;
                    else
                        question.Answer = content;
                    first = false;
                    continue;
                }

                var choice = first ? Match.Empty : ChoiceLine.Match(value);
                if (choice.Success && (question.Choices.Count > 0 || text.Length > 0))
                {
                    if (choice.Groups[1].Success || choice.Groups[3].Success)
                        question.StarredChoice = question.Choices.Count;
                    question.Choices.Add(choice.Groups[4].Value.Trim());
                }
                else if (!first && line.IsListItem && text.Length > 0)
                {
                    // Word's automatic list (أ، ب، ج...): the letters are not in the text.
                    var starred = StarredList.Match(value);
                    if (starred.Success)
                    {
                        question.StarredChoice = question.Choices.Count;
                        value = starred.Groups[1].Value.Trim();
                    }
                    question.Choices.Add(value);
                }
                else if (question.Choices.Count > 0)
                    question.Choices[^1] = question.Choices[^1] + " " + value;
                else
                {
                    if (text.Length > 0)
                        text.Append('\n');
                    text.Append(value);
                }
                first = false;
            }
            question.Text = text.ToString();
            return question;
        }

        public static List<Line> ReadDocx(byte[] data)
        {
            using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            XNamespace m = "http://schemas.openxmlformats.org/officeDocument/2006/math";
            var document = LoadXml(zip.GetEntry("word/document.xml")!);
            var body = document.Root!.Element(w + "body");
            if (body is null)
                return [];

            var lines = new List<Line>();
            foreach (var paragraph in body.Descendants(w + "p"))
            {
                var builder = new StringBuilder();
                foreach (var node in paragraph.Descendants())
                {
                    if (node.Name == w + "t" || node.Name == m + "t")
                        builder.Append(node.Value);
                    else if (node.Name == w + "tab")
                        builder.Append(' ');
                    else if (node.Name == w + "br" || node.Name == w + "cr")
                    {
                        // A line break inside a paragraph counts as a new line.
                        lines.Add(new Line(builder.ToString(), false));
                        builder.Clear();
                    }
                }
                var isList = paragraph.Element(w + "pPr")?.Element(w + "numPr") is not null;
                lines.Add(new Line(builder.ToString(), isList));
            }
            return lines;
        }

        // A 5 MB upload can unzip to gigabytes (a "zip bomb"): each part is read only up to this size.
        public const long MaxUnzippedBytes = 40L * 1024 * 1024;

        private static XDocument LoadXml(ZipArchiveEntry entry)
        {
            if (entry.Length > MaxUnzippedBytes)
                throw new InvalidDataException("This part of the file is too large.");
            using var stream = entry.Open();
            // No DTDs: a file from outside must not make the server fetch anything.
            using var reader = System.Xml.XmlReader.Create(stream, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null });
            return XDocument.Load(reader);
        }

        // ---------- Templates the teacher downloads ----------

        private static readonly string[][] Examples =
        [
            ["اختيار من متعدد", "لو الجهد 12 فولت والمقاومة 3 أوم، التيار يساوي", "2 أمبير", "4 أمبير", "36 أمبير", "", "", "", "2", "", "سهل", "1", ""],
            ["صح وغلط", "المقاومة تزيد بزيادة طول السلك", "", "", "", "", "", "", "صح", "", "متوسط", "1", ""],
            ["مقالي", "علل: تقل شدة التيار بزيادة المقاومة", "", "", "", "", "", "", "", "لأن التيار يتناسب عكسيًا مع المقاومة عند ثبوت الجهد", "صعب", "2", ""],
        ];

        public static byte[] ExcelTemplate()
        {
            var sheet = new StringBuilder();
            sheet.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sheet.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            sheet.Append("<sheetViews><sheetView workbookViewId=\"0\" rightToLeft=\"1\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            sheet.Append("<cols><col min=\"1\" max=\"1\" width=\"18\" customWidth=\"1\"/><col min=\"2\" max=\"2\" width=\"50\" customWidth=\"1\"/><col min=\"3\" max=\"8\" width=\"14\" customWidth=\"1\"/><col min=\"9\" max=\"9\" width=\"16\" customWidth=\"1\"/><col min=\"10\" max=\"10\" width=\"40\" customWidth=\"1\"/><col min=\"11\" max=\"13\" width=\"12\" customWidth=\"1\"/></cols>");
            sheet.Append("<sheetData>");
            var all = new List<string[]> { Columns };
            all.AddRange(Examples);
            for (var row = 0; row < all.Count; row++)
            {
                sheet.Append($"<row r=\"{row + 1}\">");
                for (var column = 0; column < all[row].Length; column++)
                {
                    if (all[row][column].Length == 0)
                        continue;
                    var reference = (char)('A' + column) + (row + 1).ToString(CultureInfo.InvariantCulture);
                    var style = row == 0 ? " s=\"1\"" : "";
                    sheet.Append($"<c r=\"{reference}\" t=\"inlineStr\"{style}><is><t>{System.Security.SecurityElement.Escape(all[row][column])}</t></is></c>");
                }
                sheet.Append("</row>");
            }
            sheet.Append("</sheetData></worksheet>");

            return Zip(new Dictionary<string, string>
            {
                ["[Content_Types].xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>",
                ["_rels/.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>",
                ["xl/workbook.xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"الأسئلة\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>",
                ["xl/_rels/workbook.xml.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>",
                ["xl/styles.xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"2\"><xf/><xf fontId=\"1\" applyFont=\"1\"/></cellXfs></styleSheet>",
                ["xl/worksheets/sheet1.xml"] = sheet.ToString(),
            });
        }

        public static byte[] WordTemplate()
        {
            string[] lines =
            [
                "اكتب كل سؤال برقمه، وتحته الاختيارات بحروف (أ) ب) ج) د)، وبعدها سطر \"الإجابة:\". السطور اللي من غير رقم (زي السطر ده) مش بتتحسب.",
                "",
                "1) لو الجهد 12 فولت والمقاومة 3 أوم، التيار يساوي",
                "أ) 2 أمبير",
                "ب) 4 أمبير",
                "ج) 36 أمبير",
                "الإجابة: ب",
                "الصعوبة: سهل",
                "",
                "2) المقاومة تزيد بزيادة طول السلك",
                "الإجابة: صح",
                "",
                "3) علل: تقل شدة التيار بزيادة المقاومة",
                "الإجابة النموذجية: لأن التيار يتناسب عكسيًا مع المقاومة عند ثبوت الجهد",
                "الدرجة: 2",
                "الصعوبة: صعب",
                "",
                "4) ارسم دائرة كهربية فيها بطارية ومقاومتين على التوالي",
                "النوع: صورة",
            ];
            var body = new StringBuilder();
            foreach (var line in lines)
                body.Append($"<w:p><w:pPr><w:bidi/></w:pPr><w:r><w:rPr><w:rtl/></w:rPr><w:t xml:space=\"preserve\">{System.Security.SecurityElement.Escape(line)}</w:t></w:r></w:p>");

            return Zip(new Dictionary<string, string>
            {
                ["[Content_Types].xml"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>",
                ["_rels/.rels"] = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>",
                ["word/document.xml"] = $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>{body}<w:sectPr/></w:body></w:document>",
            });
        }

        private static byte[] Zip(Dictionary<string, string> files)
        {
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var (name, content) in files)
                {
                    var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                    using var stream = entry.Open();
                    var bytes = new UTF8Encoding(false).GetBytes(content);
                    stream.Write(bytes, 0, bytes.Length);
                }
            }
            return memory.ToArray();
        }
    }
}
