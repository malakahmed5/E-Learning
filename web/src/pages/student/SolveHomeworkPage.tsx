import { useCallback, useEffect, useRef, useState } from "react";
import { Link, useParams } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { AnswerInput, MyHomework, MyQuestion } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { AuthImage, MathText } from "../../components/MathText";
import { useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, ErrorState, SkeletonRows } from "../../components/ui";
import { useI18n } from "../../i18n";
import { StateBadge } from "./MyHomeworkList";
import { QuizPanel } from "./QuizPanel";
import { AskWhy } from "./TakeExamPage";

const MAX_PHOTO_BYTES = 4 * 1024 * 1024;

// The student solves one homework: every answer is saved at once, then handed in once (E11).
// After a person approves it, the same page shows the grade and the right answers.
export function SolveHomeworkPage() {
  const { t, errorMessage, formatDateTime } = useI18n();
  const { session } = useAuth();
  const targetId = Number(useParams().targetId);
  const loader = useCallback(() => api.getMyHomework(targetId), [targetId]);
  const loaded = useLoad(loader);
  const [homework, setHomework] = useState<MyHomework | null>(null);
  // Answers on their way to the server. While any is left, the page says "saving" and warns before leaving.
  const [pending, setPending] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  // Saves go to the server one after another, in the order the student made them.
  const queue = useRef<Promise<unknown>>(Promise.resolve());

  useEffect(() => {
    if (loaded.data) setHomework(loaded.data);
  }, [loaded.data]);

  // Leaving (or reloading) the page while an answer is still being saved would lose it: ask first.
  useEffect(() => {
    if (pending === 0) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = "";
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [pending]);

  if (!session?.activeMembership) {
    return null;
  }

  // The choice shows at once (a slow phone connection must not make the answer look ignored),
  // then it is saved; if the server refuses, the old answer comes back with the reason.
  async function save(question: MyQuestion, answer: AnswerInput) {
    const before = homework;
    setPending((count) => count + 1);
    setError(null);
    setHomework((current) =>
      current && {
        ...current,
        questions: current.questions.map((q) =>
          q.questionId === question.questionId
            ? {
                ...q,
                choiceNumber: answer.choiceNumber ?? null,
                trueFalse: answer.trueFalse ?? null,
                answerText: answer.text ?? null,
                photoId: answer.photoId ?? null,
              }
            : q,
        ),
      },
    );
    try {
      const send = queue.current.then(() => api.saveMyAnswer(targetId, question.questionId, answer));
      queue.current = send.catch(() => undefined);
      setHomework(await send);
    } catch (problem) {
      setHomework(before);
      setError(errorMessage(problem));
    } finally {
      setPending((count) => count - 1);
    }
  }

  async function submit() {
    setSubmitting(true);
    setError(null);
    try {
      // Hand in only after every answer still on its way has been saved.
      await queue.current;
      setHomework(await api.submitMyHomework(targetId));
      setConfirming(false);
      window.scrollTo({ top: 0, behavior: "smooth" });
    } catch (problem) {
      setError(errorMessage(problem));
      setConfirming(false);
    } finally {
      setSubmitting(false);
    }
  }

  const unanswered = homework?.questions.filter((q) => q.choiceNumber === null && q.trueFalse === null && !q.answerText && q.photoId === null).length ?? 0;

  return (
    <AppLayout navItems={[]}>
      <PageHeader
        title={homework?.title ?? t("myHomework.title")}
        subtitle={homework ? (homework.canAnswer ? t("myHomework.closesAtShort", { time: formatDateTime(homework.closesAt) }) : undefined) : undefined}
        action={
          <Link className="btn btn-secondary" to="/">
            {t("myHomework.back")}
          </Link>
        }
      />

      {loaded.error !== null && <ErrorState message={errorMessage(loaded.error)} onRetry={loaded.reload} />}
      {loaded.error === null && homework === null && <SkeletonRows />}
      {error && <Alert>{error}</Alert>}

      {homework !== null && (
        <>
          <section className="card homework-status">
            <StateBadge state={homework.state} />
            {homework.state === "Approved" && (
              <p className="review-total">
                {t("homework.score")}: <strong>{homework.score} / {homework.maxScore}</strong>
              </p>
            )}
            {homework.state === "Submitted" && <p>{t("myHomework.submittedNote")}</p>}
            {homework.state === "Missed" && <p>{t("myHomework.missedNote")}</p>}
            {homework.lockedBy && (
              <p className="lock-note">
                {t("myHomework.lockedBy", { title: homework.lockedBy.title })}{" "}
                <Link to={`/my/homework/${homework.lockedBy.targetId}`}>{t("myHomework.goToQuiz")}</Link>
              </p>
            )}
            {homework.canAnswer && (
              <p className="muted small" role="status">
                {pending > 0 ? t("myHomework.saving") : t("myHomework.savedAutomatically")}
              </p>
            )}
          </section>

          {homework.quiz && (homework.state === "Submitted" || homework.state === "Approved") && (
            <QuizPanel targetId={targetId} status={homework.quiz} onChanged={loaded.reload} />
          )}

          <ol className="question-list solve-list">
            {homework.questions.map((question, index) => (
              <SolveItem
                key={question.questionId}
                targetId={targetId}
                number={index + 1}
                question={question}
                canAnswer={homework.canAnswer}
                approved={homework.state === "Approved"}
                saving={pending > 0}
                onSave={(answer) => save(question, answer)}
                onError={setError}
              />
            ))}
          </ol>

          {homework.canAnswer && (
            <div className="submit-bar">
              <Button onClick={() => setConfirming(true)}>{t("myHomework.submit")}</Button>
            </div>
          )}
        </>
      )}

      {confirming && (
        <ConfirmDialog
          title={t("myHomework.submitTitle")}
          body={unanswered > 0 ? t("myHomework.submitBodyMissing", { count: String(unanswered) }) : t("myHomework.submitBody")}
          confirmLabel={t("myHomework.submit")}
          busy={submitting}
          onConfirm={submit}
          onCancel={() => setConfirming(false)}
        />
      )}
    </AppLayout>
  );
}

function SolveItem({ targetId, number, question, canAnswer, approved, saving, onSave, onError }: {
  targetId: number;
  number: number;
  question: MyQuestion;
  canAnswer: boolean;
  approved: boolean;
  saving: boolean;
  onSave: (answer: AnswerInput) => void;
  onError: (message: string | null) => void;
}) {
  const { t, errorMessage } = useI18n();
  const [text, setText] = useState(question.answerText ?? "");
  const [uploading, setUploading] = useState(false);
  const fileInput = useRef<HTMLInputElement | null>(null);
  const name = `q-${question.questionId}`;

  async function uploadPhoto(file: File) {
    onError(null);
    if (file.size > MAX_PHOTO_BYTES) {
      onError(t("errors.Homework.PhotoTooLarge"));
      return;
    }
    setUploading(true);
    try {
      const photo = await api.uploadAnswerPhoto(file);
      onSave({ photoId: photo.id });
    } catch (problem) {
      onError(errorMessage(problem));
    } finally {
      setUploading(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  }

  return (
    <li className="question-card" aria-label={t("homework.questionNumber", { number: String(number) })}>
      <div className="question-tags">
        <span className="muted small">
          {t("homework.questionNumber", { number: String(number) })} · {t("bank.points", { count: String(question.points) })}
        </span>
        {approved && question.awardedPoints !== null && (
          <span className={question.awardedPoints >= question.points ? "badge badge-success" : "badge badge-muted"}>
            {question.awardedPoints} / {question.points}
          </span>
        )}
      </div>
      <p className="question-text">
        <MathText text={question.text} />
      </p>
      {question.imageId !== null && <AuthImage path={`/api/my/homework/${targetId}/images/${question.imageId}`} alt={t("bank.picture")} />}

      {question.type === "MultipleChoice" && (
        <fieldset className="answer-options" disabled={!canAnswer}>
          <legend className="visually-hidden">{t("homework.questionNumber", { number: String(number) })}</legend>
          {question.choices.map((choice, index) => {
            const choiceNumber = index + 1;
            const isRight = approved && question.correctChoiceNumber === choiceNumber;
            return (
              <label key={index} className={["answer-option", question.choiceNumber === choiceNumber ? "is-chosen" : "", isRight ? "is-correct" : ""].join(" ")}>
                <input type="radio" name={name} checked={question.choiceNumber === choiceNumber} onChange={() => onSave({ choiceNumber })} />
                <MathText text={choice} />
                {isRight && <span className="visually-hidden"> ({t("bank.rightAnswer")})</span>}
              </label>
            );
          })}
        </fieldset>
      )}

      {question.type === "TrueFalse" && (
        <fieldset className="answer-options answer-options-row" disabled={!canAnswer}>
          <legend className="visually-hidden">{t("homework.questionNumber", { number: String(number) })}</legend>
          {[true, false].map((value) => (
            <label key={String(value)} className={["answer-option", question.trueFalse === value ? "is-chosen" : "", approved && question.correctAnswer === value ? "is-correct" : ""].join(" ")}>
              <input type="radio" name={name} checked={question.trueFalse === value} onChange={() => onSave({ trueFalse: value })} />
              {value ? t("bank.true") : t("bank.false")}
            </label>
          ))}
        </fieldset>
      )}

      {question.type === "Written" && (
        <div className="field">
          <label htmlFor={name} className="visually-hidden">
            {t("myHomework.yourAnswer")}
          </label>
          <textarea
            id={name}
            className="input textarea"
            rows={4}
            maxLength={4000}
            value={text}
            disabled={!canAnswer}
            placeholder={t("myHomework.writeHere")}
            onChange={(event) => setText(event.target.value)}
            onBlur={() => canAnswer && text !== (question.answerText ?? "") && onSave({ text })}
          />
          {/* Always the same height, so the page does not jump when the answer gets saved
              (a jump made the next click, for example on "hand in", miss its button). */}
          {canAnswer && (
            <div className="answer-save-row">
              {text !== (question.answerText ?? "") ? (
                <Button variant="secondary" busy={saving} onClick={() => onSave({ text })}>
                  {t("myHomework.saveAnswer")}
                </Button>
              ) : (
                question.answerText && <span className="muted small">✓ {t("myHomework.answerSaved")}</span>
              )}
            </div>
          )}
        </div>
      )}

      {question.type === "Photo" && (
        <div className="field">
          {question.photoId !== null && <AuthImage path={`/api/my/homework/photos/${question.photoId}`} alt={t("homework.studentPhoto")} />}
          {canAnswer && (
            <>
              <input
                ref={fileInput}
                type="file"
                accept="image/png,image/jpeg,image/webp"
                capture="environment"
                className="visually-hidden"
                id={`${name}-photo`}
                onChange={(event) => event.target.files?.[0] && uploadPhoto(event.target.files[0])}
              />
              <Button type="button" variant="secondary" busy={uploading} onClick={() => fileInput.current?.click()}>
                {question.photoId === null ? t("myHomework.addPhoto") : t("myHomework.changePhoto")}
              </Button>
              <p className="field-hint">{t("myHomework.photoHint")}</p>
            </>
          )}
        </div>
      )}

      {approved && question.awardedPoints !== null && question.awardedPoints < question.points && question.answerId && <AskWhy homeworkAnswerId={question.answerId} />}
      {approved && question.modelAnswer && (
        <p className="small model-answer">
          {t("bank.modelAnswer")}: <MathText text={question.modelAnswer} />
        </p>
      )}
    </li>
  );
}
