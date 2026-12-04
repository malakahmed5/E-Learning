import { useRef, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import { DIFFICULTIES, QUESTION_KINDS, type Chapter, type Difficulty, type Question, type QuestionChoice, type QuestionKind } from "../../api/types";
import { EquationDialog } from "../../components/EquationDialog";
import { MathText, QuestionPicture } from "../../components/MathText";
import { SelectField } from "../../components/shared";
import { Alert, Button, Dialog, Field } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";

const MAX_IMAGE_BYTES = 1024 * 1024;

// Which text box the equation editor writes into.
type EquationTarget = { field: "text" } | { field: "modelAnswer" } | { field: "choice"; index: number };

// Adds or changes one bank question (decisions E1, E4, E5).
export function QuestionDialog({ question, chapters, defaultChapterId, defaultTopicId, onClose, onSaved }: {
  question: Question | null;
  chapters: Chapter[];
  defaultChapterId: number | null;
  defaultTopicId: number | null;
  onClose: () => void;
  onSaved: () => void;
}) {
  const { t, errorMessage } = useI18n();
  const firstChapter = question?.chapterId ?? defaultChapterId ?? chapters[0]?.id ?? 0;

  const [chapterId, setChapterId] = useState(firstChapter);
  const [topicId, setTopicId] = useState<number | null>(question ? question.topicId : defaultChapterId === firstChapter ? defaultTopicId : null);
  const [type, setType] = useState<QuestionKind>(question?.type ?? "MultipleChoice");
  const [difficulty, setDifficulty] = useState<Difficulty>(question?.difficulty ?? "Medium");
  const [text, setText] = useState(question?.text ?? "");
  const [points, setPoints] = useState(String(question?.points ?? 1));
  const [imageId, setImageId] = useState<number | null>(question?.imageId ?? null);
  const [correctAnswer, setCorrectAnswer] = useState<boolean | null>(question?.correctAnswer ?? null);
  const [modelAnswer, setModelAnswer] = useState(question?.modelAnswer ?? "");
  const [choices, setChoices] = useState<QuestionChoice[]>(
    question?.choices.length ? question.choices : [{ text: "", isCorrect: true }, { text: "", isCorrect: false }, { text: "", isCorrect: false }, { text: "", isCorrect: false }],
  );
  const [equationFor, setEquationFor] = useState<EquationTarget | null>(null);
  const [busy, setBusy] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const fileInput = useRef<HTMLInputElement | null>(null);

  // The chapter list shows only chapters in use; a question in an archived chapter still shows its own.
  const chapterOptions = chapters.some((chapter) => chapter.id === chapterId) || !question ? chapters : [...chapters, { id: question.chapterId, name: question.chapterName, topics: [] } as unknown as Chapter];
  const topics = (chapters.find((chapter) => chapter.id === chapterId)?.topics ?? []).filter((topic) => !topic.isArchived || topic.id === topicId);

  function insertEquation(latex: string) {
    const piece = ` \\(${latex}\\) `;
    if (equationFor?.field === "text") setText((current) => (current + piece).trimStart());
    else if (equationFor?.field === "modelAnswer") setModelAnswer((current) => (current + piece).trimStart());
    else if (equationFor?.field === "choice") {
      const index = equationFor.index;
      setChoices((current) => current.map((choice, i) => (i === index ? { ...choice, text: (choice.text + piece).trim() } : choice)));
    }
    setEquationFor(null);
  }

  async function uploadImage(file: File) {
    setError(null);
    if (file.size > MAX_IMAGE_BYTES) {
      setError(t("errors.Exams.ImageTooLarge"));
      return;
    }
    setUploading(true);
    try {
      const uploaded = await api.uploadQuestionImage(file);
      setImageId(uploaded.id);
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setUploading(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api.saveQuestion(question?.id ?? null, {
        chapterId,
        topicId,
        type,
        difficulty,
        text: text.trim(),
        imageId,
        correctAnswer: type === "TrueFalse" ? correctAnswer : null,
        modelAnswer: type === "Written" || type === "Photo" ? modelAnswer.trim() || null : null,
        points: Number(points) || 1,
        choices: type === "MultipleChoice" ? choices.map((choice) => ({ text: choice.text.trim(), isCorrect: choice.isCorrect })) : [],
      });
      onSaved();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <Dialog title={question ? t("bank.editQuestion") : t("bank.newQuestion")} onClose={onClose}>
        <form onSubmit={save} noValidate className="question-form">
          {error && <Alert>{error}</Alert>}

          <div className="form-row">
            <SelectField
              label={t("bank.chapter")}
              value={chapterId}
              onChange={(event) => {
                setChapterId(Number(event.target.value));
                setTopicId(null);
              }}
            >
              {chapterOptions.map((chapter) => (
                <option key={chapter.id} value={chapter.id}>
                  {chapter.name}
                </option>
              ))}
            </SelectField>
            <SelectField label={t("bank.topic")} value={topicId ?? ""} onChange={(event) => setTopicId(event.target.value === "" ? null : Number(event.target.value))}>
              <option value="">{t("bank.wholeChapter")}</option>
              {topics.map((topic) => (
                <option key={topic.id} value={topic.id}>
                  {topic.name}
                </option>
              ))}
            </SelectField>
          </div>

          <div className="form-row">
            <SelectField label={t("bank.type")} value={type} onChange={(event) => setType(event.target.value as QuestionKind)}>
              {QUESTION_KINDS.map((kind) => (
                <option key={kind} value={kind}>
                  {t(`bank.type.${kind}` as TranslationKey)}
                </option>
              ))}
            </SelectField>
            <SelectField label={t("bank.difficulty")} value={difficulty} onChange={(event) => setDifficulty(event.target.value as Difficulty)}>
              {DIFFICULTIES.map((level) => (
                <option key={level} value={level}>
                  {t(`bank.difficulty.${level}` as TranslationKey)}
                </option>
              ))}
            </SelectField>
            <Field label={t("bank.pointsLabel")} type="number" inputMode="numeric" min={1} max={100} value={points} onChange={(event) => setPoints(event.target.value)} />
          </div>

          <TextArea label={t("bank.text")} value={text} onChange={setText} maxLength={4000} onEquation={() => setEquationFor({ field: "text" })} />
          {text.includes("\\(") && (
            <p className="question-preview small">
              {t("equation.preview")}: <MathText text={text} />
            </p>
          )}

          <div className="field">
            <span className="field-label">{t("bank.picture")}</span>
            {imageId !== null && <QuestionPicture imageId={imageId} alt={t("bank.picture")} />}
            <div className="row-actions">
              <input
                ref={fileInput}
                type="file"
                accept="image/png,image/jpeg,image/webp"
                className="visually-hidden"
                id="question-image"
                onChange={(event) => event.target.files?.[0] && uploadImage(event.target.files[0])}
              />
              <Button type="button" variant="secondary" busy={uploading} onClick={() => fileInput.current?.click()}>
                {imageId === null ? t("bank.addPicture") : t("bank.changePicture")}
              </Button>
              {imageId !== null && (
                <Button type="button" variant="ghost" onClick={() => setImageId(null)}>
                  {t("bank.removePicture")}
                </Button>
              )}
            </div>
            <p className="field-hint">{t("myPage.imageRules")}</p>
          </div>

          {type === "MultipleChoice" && (
            <fieldset className="choices-editor">
              <legend>{t("bank.choices")}</legend>
              <p className="field-hint">{t("bank.choicesHelp")}</p>
              {choices.map((choice, index) => (
                <div key={index} className="choice-row">
                  <input
                    type="radio"
                    name="right-choice"
                    checked={choice.isCorrect}
                    aria-label={t("bank.markRight", { number: String(index + 1) })}
                    onChange={() => setChoices((current) => current.map((item, i) => ({ ...item, isCorrect: i === index })))}
                  />
                  <input
                    className="input"
                    aria-label={t("bank.choiceNumber", { number: String(index + 1) })}
                    value={choice.text}
                    maxLength={1000}
                    onChange={(event) => setChoices((current) => current.map((item, i) => (i === index ? { ...item, text: event.target.value } : item)))}
                  />
                  <button type="button" className="icon-button" aria-label={t("bank.equationInChoice", { number: String(index + 1) })} onClick={() => setEquationFor({ field: "choice", index })}>
                    ∑
                  </button>
                  <button
                    type="button"
                    className="icon-button"
                    aria-label={t("bank.removeChoice", { number: String(index + 1) })}
                    disabled={choices.length <= 2}
                    onClick={() => setChoices((current) => {
                      const next = current.filter((_, i) => i !== index);
                      return next.some((item) => item.isCorrect) ? next : next.map((item, i) => ({ ...item, isCorrect: i === 0 }));
                    })}
                  >
                    ×
                  </button>
                </div>
              ))}
              {choices.length < 6 && (
                <Button type="button" variant="ghost" onClick={() => setChoices((current) => [...current, { text: "", isCorrect: false }])}>
                  {t("bank.addChoice")}
                </Button>
              )}
            </fieldset>
          )}

          {type === "TrueFalse" && (
            <fieldset className="choices-editor">
              <legend>{t("bank.rightAnswer")}</legend>
              <label className="radio-row">
                <input type="radio" name="true-false" checked={correctAnswer === true} onChange={() => setCorrectAnswer(true)} /> {t("bank.true")}
              </label>
              <label className="radio-row">
                <input type="radio" name="true-false" checked={correctAnswer === false} onChange={() => setCorrectAnswer(false)} /> {t("bank.false")}
              </label>
            </fieldset>
          )}

          {(type === "Written" || type === "Photo") && (
            <TextArea
              label={t("bank.modelAnswer")}
              hint={t("bank.modelAnswerHint")}
              value={modelAnswer}
              onChange={setModelAnswer}
              maxLength={4000}
              onEquation={() => setEquationFor({ field: "modelAnswer" })}
            />
          )}

          <div className="dialog-footer">
            <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
              {t("common.cancel")}
            </Button>
            <Button type="submit" busy={busy} disabled={text.trim().length < 2 || uploading}>
              {t("common.save")}
            </Button>
          </div>
        </form>
      </Dialog>

      {equationFor !== null && <EquationDialog onInsert={insertEquation} onClose={() => setEquationFor(null)} />}
    </>
  );
}

function TextArea({ label, hint, value, onChange, maxLength, onEquation }: {
  label: string;
  hint?: string;
  value: string;
  onChange: (value: string) => void;
  maxLength: number;
  onEquation: () => void;
}) {
  const { t } = useI18n();
  const id = label.replace(/\s+/g, "-");
  return (
    <div className="field">
      <div className="field-label-row">
        <label htmlFor={id}>{label}</label>
        <button type="button" className="link-button small" onClick={onEquation}>
          ∑ {t("equation.button")}
        </button>
      </div>
      <textarea id={id} className="input textarea" rows={3} value={value} maxLength={maxLength} onChange={(event) => onChange(event.target.value)} />
      {hint && <p className="field-hint">{hint}</p>}
    </div>
  );
}
