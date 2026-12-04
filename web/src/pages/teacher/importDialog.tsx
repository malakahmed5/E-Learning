import { useRef, useState } from "react";
import * as api from "../../api/endpoints";
import { DIFFICULTIES, type Chapter, type Difficulty, type ImportPreview } from "../../api/types";
import { MathText } from "../../components/MathText";
import { SelectField } from "../../components/shared";
import { Alert, Button, Dialog, Field } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";

const MAX_IMPORT_BYTES = 5 * 1024 * 1024;

// E2: questions from a Word or Excel file. The teacher sees every question with its problems first,
// and saves the ones that are ready (all together, or none).
export function ImportQuestionsDialog({ chapters, defaultChapterId, onClose, onImported }: {
  chapters: Chapter[];
  defaultChapterId: number | null;
  onClose: () => void;
  onImported: (count: number) => void;
}) {
  const { t, errorMessage } = useI18n();
  const [chapterId, setChapterId] = useState<number>(defaultChapterId ?? chapters[0]?.id ?? 0);
  const [difficulty, setDifficulty] = useState<Difficulty>("Medium");
  const [points, setPoints] = useState("1");
  const [fileName, setFileName] = useState<string | null>(null);
  const [preview, setPreview] = useState<ImportPreview | null>(null);
  const [kept, setKept] = useState<number[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const fileInput = useRef<HTMLInputElement | null>(null);

  async function read(file: File) {
    setError(null);
    setPreview(null);
    if (file.size > MAX_IMPORT_BYTES) {
      setError(t("errors.Exams.ImportFileTooLarge"));
      return;
    }
    setBusy(true);
    try {
      const result = await api.previewQuestionImport(file, chapterId, difficulty, Number(points) || 1);
      setFileName(file.name);
      setPreview(result);
      setKept(result.rows.map((row, index) => (row.question ? index : -1)).filter((index) => index >= 0));
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  }

  async function save() {
    if (!preview) return;
    setBusy(true);
    setError(null);
    try {
      const questions = kept.map((index) => preview.rows[index].question!).filter(Boolean);
      const result = await api.importQuestions(questions);
      onImported(result.created);
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  async function download(format: "xlsx" | "docx") {
    setError(null);
    try {
      const url = await api.questionImportTemplateUrl(format);
      const link = document.createElement("a");
      link.href = url;
      link.download = format === "xlsx" ? "questions-template.xlsx" : "questions-template.docx";
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(() => URL.revokeObjectURL(url), 10_000);
    } catch (problem) {
      setError(errorMessage(problem));
    }
  }

  return (
    <Dialog title={t("import.title")} onClose={onClose}>
      <div className="question-form">
        {error && <Alert>{error}</Alert>}
        <p className="field-hint">{t("import.hint")}</p>
        <div className="row-actions">
          <Button type="button" variant="secondary" onClick={() => download("xlsx")}>
            {t("import.templateExcel")}
          </Button>
          <Button type="button" variant="secondary" onClick={() => download("docx")}>
            {t("import.templateWord")}
          </Button>
        </div>

        <div className="form-row">
          <SelectField label={t("bank.chapter")} value={chapterId} onChange={(event) => { setChapterId(Number(event.target.value)); setPreview(null); }}>
            {chapters.map((chapter) => (
              <option key={chapter.id} value={chapter.id}>
                {chapter.name}
              </option>
            ))}
          </SelectField>
          <SelectField label={t("import.defaultDifficulty")} value={difficulty} onChange={(event) => { setDifficulty(event.target.value as Difficulty); setPreview(null); }}>
            {DIFFICULTIES.map((level) => (
              <option key={level} value={level}>
                {t(`bank.difficulty.${level}` as TranslationKey)}
              </option>
            ))}
          </SelectField>
          <Field label={t("import.defaultPoints")} type="number" inputMode="numeric" min={1} max={100} value={points} onChange={(event) => { setPoints(event.target.value); setPreview(null); }} />
        </div>
        <p className="field-hint">{t("import.defaultsHint")}</p>

        <input ref={fileInput} type="file" className="visually-hidden" id="import-file" accept=".xlsx,.docx,.csv,.txt" onChange={(event) => event.target.files?.[0] && read(event.target.files[0])} />
        <div className="row-actions">
          <Button type="button" busy={busy && preview === null} onClick={() => fileInput.current?.click()} disabled={chapterId === 0}>
            {fileName ? t("import.another") : t("import.choose")}
          </Button>
          {fileName && <span className="small">📄 {fileName}</span>}
        </div>

        {preview && (
          <>
            <p className="small" role="status">
              {t("import.summary", { total: String(preview.rows.length), ready: String(preview.ready) })}
              {preview.truncated && <> {t("import.truncated")}</>}
            </p>
            <PreviewList preview={preview} kept={kept} setKept={setKept} />
          </>
        )}

        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="button" busy={busy && preview !== null} disabled={!preview || kept.length === 0} onClick={save}>
            {t("import.save", { count: String(kept.length) })}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}

// Every question read (or written by the AI) with its problems; the teacher unticks what they do not want.
export function PreviewList({ preview, kept, setKept, rowLabel = "import.row" }: {
  preview: ImportPreview;
  kept: number[];
  setKept: (update: (current: number[]) => number[]) => void;
  rowLabel?: TranslationKey;
}) {
  const { t } = useI18n();
  return (
            <ul className="pick-list import-list">
              {preview.rows.map((row, index) => (
                <li key={index} className={row.question ? "" : "import-problem"}>
                  <label className="pick-row">
                    <input
                      type="checkbox"
                      disabled={!row.question}
                      checked={kept.includes(index)}
                      onChange={() => setKept((current) => (current.includes(index) ? current.filter((i) => i !== index) : [...current, index]))}
                      aria-label={t("import.keep", { row: String(row.row) })}
                    />
                    <span>
                      <span className="muted small">{t(rowLabel, { row: String(row.row) })} · </span>
                      {row.text ? <MathText text={row.text} /> : <em className="muted">{t("import.noText")}</em>}
                      {row.type && <span className="muted small"> · {t(`bank.type.${row.type}` as TranslationKey)}</span>}
                      {row.question && <span className="muted small"> · {t(`bank.difficulty.${row.question.difficulty}` as TranslationKey)} · {t("bank.points", { count: String(row.question.points) })}</span>}
                      {row.topicName && <span className="muted small"> · {row.topicName}</span>}
                      {row.problems.length > 0 && (
                        <span className="import-problems">
                          {row.problems.map((code) => (
                            <span key={code} className="badge badge-danger">
                              {t(`import.problem.${code}` as TranslationKey)}
                            </span>
                          ))}
                        </span>
                      )}
                    </span>
                  </label>
                </li>
              ))}
            </ul>
  );
}
