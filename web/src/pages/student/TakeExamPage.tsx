import { useCallback, useEffect, useRef, useState } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { AnswerInput, ExamSession, ExamSessionQuestion } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { AuthImage, MathText } from "../../components/MathText";
import { PdfViewer } from "../../components/PdfViewer";
import { useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, ErrorState, SkeletonRows } from "../../components/ui";
import { useI18n } from "../../i18n";
import { StateBadge } from "./MyHomeworkList";

const MAX_PHOTO_BYTES = 4 * 1024 * 1024;

// "12:05" from a number of seconds.
export function clock(seconds: number): string {
  const safe = Math.max(0, Math.floor(seconds));
  const hours = Math.floor(safe / 3600);
  const minutes = Math.floor((safe % 3600) / 60);
  const rest = safe % 60;
  const two = (n: number) => String(n).padStart(2, "0");
  return hours > 0 ? `${hours}:${two(minutes)}:${two(rest)}` : `${two(minutes)}:${two(rest)}`;
}

// One exam attempt (E8, E10, E11): answers are saved one by one, a countdown shows the time left
// (from the server's clock), leaving the page is reported, and when the time runs out the page shows the hand-in.
export function TakeExamPage() {
  const { t, errorMessage } = useI18n();
  const { session } = useAuth();
  const attemptId = Number(useParams().attemptId);
  const loaded = useLoad(useCallback(() => api.getMyAttempt(attemptId), [attemptId]));
  const loadPaper = useCallback(() => api.myExamPaperUrl(attemptId), [attemptId]);
  const [exam, setExam] = useState<ExamSession | null>(null);
  const [secondsLeft, setSecondsLeft] = useState<number | null>(null);
  const [pending, setPending] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const queue = useRef<Promise<unknown>>(Promise.resolve());

  useEffect(() => {
    if (loaded.data) setExam(loaded.data);
  }, [loaded.data]);

  // The countdown uses the server's clock: the difference is measured once, so a wrong phone clock does not matter.
  useEffect(() => {
    if (!exam?.canAnswer) {
      setSecondsLeft(null);
      return;
    }
    const offset = new Date(exam.serverNow).getTime() - Date.now();
    const deadline = new Date(exam.deadlineAt).getTime();
    const tick = () => {
      const left = (deadline - (Date.now() + offset)) / 1000;
      setSecondsLeft(left);
      if (left <= 0) {
        // Time is over: the server has handed it in; show the final state.
        window.clearInterval(timer);
        queue.current.finally(() => loaded.reload());
      }
    };
    const timer = window.setInterval(tick, 1000);
    tick();
    return () => window.clearInterval(timer);
  }, [exam?.canAnswer, exam?.deadlineAt, exam?.serverNow, loaded]);

  // E10: tell the server when the student leaves the page (another tab or app) and comes back.
  useEffect(() => {
    if (!exam?.canAnswer) return;
    const report = () => {
      void api.recordExamPage(attemptId, document.visibilityState === "hidden").catch(() => undefined);
    };
    document.addEventListener("visibilitychange", report);
    return () => document.removeEventListener("visibilitychange", report);
  }, [exam?.canAnswer, attemptId]);

  // Leaving while an answer is still being saved would lose it.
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

  async function save(question: ExamSessionQuestion, answer: AnswerInput) {
    const before = exam;
    setPending((count) => count + 1);
    setError(null);
    setExam((current) =>
      current && {
        ...current,
        questions: current.questions.map((q) =>
          q.questionId === question.questionId
            ? { ...q, choiceNumber: answer.choiceNumber ?? null, trueFalse: answer.trueFalse ?? null, answerText: answer.text ?? null, photoId: answer.photoId ?? null }
            : q,
        ),
      },
    );
    try {
      const send = queue.current.then(() => api.saveExamAnswer(attemptId, question.questionId, answer));
      queue.current = send.catch(() => undefined);
      setExam(await send);
    } catch (problem) {
      setExam(before);
      setError(errorMessage(problem));
    } finally {
      setPending((count) => count - 1);
    }
  }

  async function submit() {
    setSubmitting(true);
    setError(null);
    try {
      await queue.current;
      setExam(await api.submitExam(attemptId));
      setConfirming(false);
      window.scrollTo({ top: 0, behavior: "smooth" });
    } catch (problem) {
      setError(errorMessage(problem));
      setConfirming(false);
    } finally {
      setSubmitting(false);
    }
  }

  const unanswered = exam?.questions.filter((q) => q.choiceNumber === null && q.trueFalse === null && !q.answerText && q.photoId === null).length ?? 0;
  const approved = exam?.state === "Approved";

  return (
    <AppLayout navItems={[]}>
      <PageHeader
        title={exam?.title ?? t("myExams.title")}
        subtitle={exam ? t("quiz.attempt", { number: String(exam.attemptNumber), max: String(exam.maxAttempts) }) : undefined}
        action={
          <Link className="btn btn-secondary" to="/">
            {t("myHomework.back")}
          </Link>
        }
      />
      {loaded.error !== null && <ErrorState message={errorMessage(loaded.error)} onRetry={loaded.reload} />}
      {loaded.error === null && exam === null && <SkeletonRows />}
      {error && <Alert>{error}</Alert>}

      {exam !== null && (
        <>
          <section className="card homework-status">
            <StateBadge state={exam.state} />
            {exam.canAnswer && secondsLeft !== null && (
              <p className={secondsLeft < 300 ? "exam-clock is-low" : "exam-clock"} role="timer" aria-live="off">
                {t("myExams.timeLeft")}: <strong dir="ltr">{clock(secondsLeft)}</strong>
              </p>
            )}
            {exam.canAnswer && (
              <p className="muted small" role="status">
                {pending > 0 ? t("myHomework.saving") : t("myExams.rules")}
              </p>
            )}
            {exam.state === "Submitted" && <p>{t("myExams.submittedNote")}</p>}
            {approved && (
              <p className="review-total">
                {t("homework.score")}: <strong>{exam.score} / {exam.maxScore}</strong>
              </p>
            )}
          </section>

          {exam.hasPaper && <PdfViewer load={loadPaper} title={t("paper.title")} />}
          {exam.hasPaper && <h2 className="sheet-title">{t("paper.sheetTitle")}</h2>}

          <ol className={exam.hasPaper ? "question-list solve-list sheet-answers" : "question-list solve-list"}>
            {exam.questions.map((question, index) => (
              <ExamItem
                key={question.questionId}
                attemptId={attemptId}
                number={index + 1}
                question={question}
                onPaper={exam.hasPaper}
                canAnswer={exam.canAnswer}
                approved={approved}
                saving={pending > 0}
                onSave={(answer) => save(question, answer)}
                onError={setError}
              />
            ))}
          </ol>

          {exam.canAnswer && (
            <div className="submit-bar">
              <Button onClick={() => setConfirming(true)}>{t("myExams.submit")}</Button>
            </div>
          )}
        </>
      )}

      {confirming && (
        <ConfirmDialog
          title={t("myExams.submitTitle")}
          body={unanswered > 0 ? t("myHomework.submitBodyMissing", { count: String(unanswered) }) : t("myHomework.submitBody")}
          confirmLabel={t("myExams.submit")}
          busy={submitting}
          onConfirm={submit}
          onCancel={() => setConfirming(false)}
        />
      )}
    </AppLayout>
  );
}

// Module 6 (A11): after approval, the student asks the chatbot why an answer was wrong.
export function AskWhy({ examAnswerId, homeworkAnswerId }: { examAnswerId?: number; homeworkAnswerId?: number | null }) {
  const { t, errorMessage } = useI18n();
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function ask() {
    setBusy(true);
    setError(null);
    try {
      const thread = await api.startMyChat({ kind: "Mistake", examAnswerId: examAnswerId ?? null, homeworkAnswerId: homeworkAnswerId ?? null });
      navigate(`/my/chat?thread=${thread.id}`);
    } catch (problem) {
      setError(errorMessage(problem));
      setBusy(false);
    }
  }

  return (
    <div className="ask-why">
      <Button variant="ghost" busy={busy} onClick={ask}>
        ❓ {t("chat.askWhy")}
      </Button>
      {error && <p className="field-error" role="alert">{error}</p>}
    </div>
  );
}

function ExamItem({ attemptId, number, question, onPaper, canAnswer, approved, saving, onSave, onError }: {
  attemptId: number;
  number: number;
  question: ExamSessionQuestion;
  // A PDF exam: the question is in the file, the card is only its answer box.
  onPaper: boolean;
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
      {!onPaper && (
        <p className="question-text">
          <MathText text={question.text} />
        </p>
      )}
      {approved && question.awardedPoints !== null && question.awardedPoints < question.points && <AskWhy examAnswerId={question.answerId} />}
      {question.imageId !== null && <AuthImage path={`/api/my/exams/attempts/${attemptId}/images/${question.imageId}`} alt={t("bank.picture")} />}

      {question.type === "MultipleChoice" && (
        <fieldset className="answer-options" disabled={!canAnswer}>
          <legend className="visually-hidden">{t("homework.questionNumber", { number: String(number) })}</legend>
          {question.choices.map((choice) => (
            <label
              key={choice.number}
              className={["answer-option", question.choiceNumber === choice.number ? "is-chosen" : "", approved && question.correctChoiceNumber === choice.number ? "is-correct" : ""].join(" ")}
            >
              <input type="radio" name={name} checked={question.choiceNumber === choice.number} onChange={() => onSave({ choiceNumber: choice.number })} />
              <MathText text={choice.text} />
            </label>
          ))}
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
              <input ref={fileInput} type="file" accept="image/png,image/jpeg,image/webp" capture="environment" className="visually-hidden" onChange={(event) => event.target.files?.[0] && uploadPhoto(event.target.files[0])} />
              <Button type="button" variant="secondary" busy={uploading} onClick={() => fileInput.current?.click()}>
                {question.photoId === null ? t("myHomework.addPhoto") : t("myHomework.changePhoto")}
              </Button>
            </>
          )}
        </div>
      )}

      {approved && question.modelAnswer && (
        <p className="small model-answer">
          {t("bank.modelAnswer")}: <MathText text={question.modelAnswer} />
        </p>
      )}
    </li>
  );
}
