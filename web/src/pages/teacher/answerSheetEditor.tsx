import { useRef, useState } from "react";
import * as api from "../../api/endpoints";
import type { AnswerSheetItem, QuestionKind } from "../../api/types";
import { QUESTION_KINDS } from "../../api/types";
import { Alert, Button, Field } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";

export const SHEET_LETTERS = ["أ", "ب", "ج", "د", "هـ", "و"];
const MAX_PAPER_BYTES = 20 * 1024 * 1024;

export function newSheetItem(): AnswerSheetItem {
  return { type: "MultipleChoice", choiceCount: 4, correctChoice: null, correctAnswer: null, modelAnswer: null, points: 1 };
}

// A box is ready when its right answer is chosen (written and photo answers are graded by a person).
export function sheetItemReady(item: AnswerSheetItem): boolean {
  if (item.type === "MultipleChoice") return item.correctChoice !== null && item.correctChoice <= item.choiceCount;
  if (item.type === "TrueFalse") return item.correctAnswer !== null;
  return true;
}

// E2: the PDF of the exam and its answer sheet: for each question in the file, its type, its right answer and its marks.
export function AnswerSheetEditor({
  paper,
  onPaper,
  items,
  onItems,
}: {
  paper: { id: number; name: string; localUrl: string } | null;
  onPaper: (paper: { id: number; name: string; localUrl: string } | null) => void;
  items: AnswerSheetItem[];
  onItems: (items: AnswerSheetItem[]) => void;
}) {
  const { t, errorMessage } = useI18n();
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [count, setCount] = useState(String(items.length || 10));
  const fileInput = useRef<HTMLInputElement | null>(null);

  async function upload(file: File) {
    setError(null);
    if (file.size > MAX_PAPER_BYTES) {
      setError(t("errors.Exam.PaperTooLarge"));
      return;
    }
    setUploading(true);
    try {
      const saved = await api.uploadExamPaper(file);
      onPaper({ id: saved.id, name: file.name, localUrl: URL.createObjectURL(file) });
      if (items.length === 0) onItems(Array.from({ length: Number(count) || 10 }, newSheetItem));
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setUploading(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  }

  function resize(value: string) {
    setCount(value);
    const wanted = Math.min(Math.max(Number(value) || 0, 0), 100);
    if (wanted === 0) return;
    onItems(wanted <= items.length ? items.slice(0, wanted) : [...items, ...Array.from({ length: wanted - items.length }, newSheetItem)]);
  }

  function change(index: number, patch: Partial<AnswerSheetItem>) {
    onItems(items.map((item, i) => (i === index ? { ...item, ...patch } : item)));
  }

  const total = items.reduce((sum, item) => sum + item.points, 0);
  const missing = items.filter((item) => !sheetItemReady(item)).length;

  return (
    <div className="answer-sheet-editor">
      {error && <Alert>{error}</Alert>}
      <p className="field-hint">{t("paper.hint")}</p>
      <div className="row-actions">
        <input ref={fileInput} type="file" accept="application/pdf,.pdf" className="visually-hidden" id="exam-paper-file" onChange={(event) => event.target.files?.[0] && upload(event.target.files[0])} />
        <Button type="button" variant="secondary" busy={uploading} onClick={() => fileInput.current?.click()}>
          {paper ? t("paper.change") : t("paper.upload")}
        </Button>
        {paper && (
          <>
            <span className="small">📄 {paper.name}</span>
            <a className="btn btn-ghost btn-small" href={paper.localUrl} target="_blank" rel="noreferrer">
              {t("paper.open")}
            </a>
          </>
        )}
      </div>

      {paper && (
        <>
          <div className="form-row">
            <Field label={t("paper.count")} type="number" inputMode="numeric" min={1} max={100} value={count} onChange={(event) => resize(event.target.value)} />
          </div>
          <p className="small">
            {t("paper.total", { count: String(items.length), score: String(total) })}
            {missing > 0 && <span className="badge badge-warning">{t("paper.missing", { count: String(missing) })}</span>}
          </p>
          <ol className="sheet-list">
            {items.map((item, index) => {
              const number = String(index + 1);
              return (
                <li key={index} className={sheetItemReady(item) ? "sheet-row" : "sheet-row is-missing"} aria-label={t("homework.questionNumber", { number })}>
                  <strong className="sheet-number">{number}</strong>
                  <select className="input" aria-label={t("paper.typeOf", { number })} value={item.type} onChange={(event) => change(index, { type: event.target.value as QuestionKind, correctChoice: null, correctAnswer: null })}>
                    {QUESTION_KINDS.map((kind) => (
                      <option key={kind} value={kind}>
                        {t(`bank.type.${kind}` as TranslationKey)}
                      </option>
                    ))}
                  </select>

                  {item.type === "MultipleChoice" && (
                    <>
                      <select
                        className="input sheet-small"
                        aria-label={t("paper.choicesOf", { number })}
                        value={item.choiceCount}
                        onChange={(event) => {
                          const choiceCount = Number(event.target.value);
                          change(index, { choiceCount, correctChoice: item.correctChoice !== null && item.correctChoice <= choiceCount ? item.correctChoice : null });
                        }}
                      >
                        {[2, 3, 4, 5, 6].map((n) => (
                          <option key={n} value={n}>
                            {t("paper.choices", { count: String(n) })}
                          </option>
                        ))}
                      </select>
                      <span className="sheet-letters" role="radiogroup" aria-label={t("paper.rightOf", { number })}>
                        {SHEET_LETTERS.slice(0, item.choiceCount).map((letter, letterIndex) => (
                          <label key={letter} className={item.correctChoice === letterIndex + 1 ? "sheet-letter is-chosen" : "sheet-letter"}>
                            <input type="radio" name={`sheet-${index}`} checked={item.correctChoice === letterIndex + 1} onChange={() => change(index, { correctChoice: letterIndex + 1 })} aria-label={t("paper.letterOf", { number, letter })} />
                            {letter}
                          </label>
                        ))}
                      </span>
                    </>
                  )}

                  {item.type === "TrueFalse" && (
                    <span className="sheet-letters" role="radiogroup" aria-label={t("paper.rightOf", { number })}>
                      {[true, false].map((value) => (
                        <label key={String(value)} className={item.correctAnswer === value ? "sheet-letter is-chosen" : "sheet-letter"}>
                          <input type="radio" name={`sheet-${index}`} checked={item.correctAnswer === value} onChange={() => change(index, { correctAnswer: value })} aria-label={t("paper.letterOf", { number, letter: value ? t("bank.true") : t("bank.false") })} />
                          {value ? t("bank.true") : t("bank.false")}
                        </label>
                      ))}
                    </span>
                  )}

                  {(item.type === "Written" || item.type === "Photo") && (
                    <input className="input sheet-model" aria-label={t("paper.modelOf", { number })} placeholder={t("bank.modelAnswer")} maxLength={4000} value={item.modelAnswer ?? ""} onChange={(event) => change(index, { modelAnswer: event.target.value || null })} />
                  )}

                  <label className="sheet-points">
                    <span className="visually-hidden">{t("paper.pointsOf", { number })}</span>
                    <input className="input sheet-small" type="number" inputMode="numeric" min={1} max={100} value={item.points} onChange={(event) => change(index, { points: Math.min(Math.max(Number(event.target.value) || 1, 1), 100) })} />
                    <span className="muted small">{t("paper.marks")}</span>
                  </label>
                </li>
              );
            })}
          </ol>
        </>
      )}
    </div>
  );
}
