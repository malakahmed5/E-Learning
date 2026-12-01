import { useCallback, useState } from "react";
import { Link, useParams } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { AnswerReview, HomeworkState, SubmissionReview, SubmissionRow } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { AuthImage, MathText, QuestionPicture } from "../../components/MathText";
import { useLoad } from "../../components/shared";
import { Alert, Button, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { teacherNavItems } from "./teacherNav";

export function HomeworkStateBadge({ state }: { state: HomeworkState }) {
  const { t } = useI18n();
  const kind = state === "Approved" ? "badge-success" : state === "Submitted" ? "badge-warning" : state === "Missed" ? "badge-danger" : "";
  return <span className={`badge ${kind}`}>{t(`homework.state.${state}` as TranslationKey)}</span>;
}

// Who handed in one group's homework, with grading and approval (E11, E12).
export function HomeworkSubmissionsPage() {
  const { t, errorMessage, formatDate, formatDateTime } = useI18n();
  const { session } = useAuth();
  const targetId = Number(useParams().targetId);
  const [reviewing, setReviewing] = useState<number | null>(null);
  const [reopening, setReopening] = useState<SubmissionRow | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  const loadRows = useCallback(() => api.getTargetSubmissions(targetId), [targetId]);
  const data = useLoad(loadRows);

  if (!session?.activeMembership) {
    return null;
  }
  const info = data.data;

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader
        title={info ? `${info.title} · ${info.groupName}` : t("homework.handIns")}
        subtitle={info ? t("homework.window", { lesson: formatDate(info.lessonDate), closes: formatDateTime(info.closesAt) }) : undefined}
        action={
          <Link className="btn btn-secondary" to="/homework">
            {t("homework.back")}
          </Link>
        }
      />

      <section className="card">
        {actionError && <Alert>{actionError}</Alert>}
        {data.error !== null && <ErrorState message={errorMessage(data.error)} onRetry={data.reload} />}
        {data.error === null && info === null && <SkeletonRows />}
        {info !== null && info.rows.length === 0 && <EmptyState message={t("homework.noStudents")} />}
        {info !== null && info.rows.length > 0 && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("students.name")}</th>
                  <th scope="col">{t("homework.stateLabel")}</th>
                  <th scope="col">{t("homework.score")}</th>
                  <th scope="col">{t("homework.quiz")}</th>
                  <th scope="col">{t("common.actions")}</th>
                </tr>
              </thead>
              <tbody>
                {info.rows.map((row) => (
                  <tr key={row.studentId}>
                    <th scope="row" className="board-name">
                      {row.studentName}
                      {row.submittedAt && <div className="muted small">{formatDateTime(row.submittedAt)}</div>}
                    </th>
                    <td>
                      <HomeworkStateBadge state={row.state} />
                      {row.ungraded > 0 && <div className="muted small">{t("homework.ungraded", { count: String(row.ungraded) })}</div>}
                    </td>
                    <td>{row.score !== null ? `${row.score} / ${row.maxScore}` : row.state === "Missed" ? `0 / ${row.maxScore}` : "—"}</td>
                    <td>
                      {row.quizPassed === null ? (
                        "—"
                      ) : (
                        <span className={row.quizPassed ? "badge badge-success" : "badge badge-danger"}>
                          {row.quizPassed ? t("homework.quizPassed") : t("homework.quizFailed", { count: String(row.quizAttempts) })}
                        </span>
                      )}
                    </td>
                    <td>
                      {row.extendedUntil && <div className="muted small">{t("homework.extendedUntil", { time: formatDateTime(row.extendedUntil) })}</div>}
                      {(row.state === "Missed" || (row.state === "Open" && row.extendedUntil)) && (
                        <Button variant="ghost" onClick={() => setReopening(row)} aria-label={t("homework.reopenFor", { name: row.studentName })}>
                          {t("homework.reopen")}
                        </Button>
                      )}
                      {row.submissionId !== null && row.quizPassed === false && (
                        <Button
                          variant="ghost"
                          aria-label={t("homework.resetQuizFor", { name: row.studentName })}
                          onClick={async () => {
                            setActionError(null);
                            try {
                              await api.resetQuiz(row.submissionId!);
                              setToast(t("homework.quizResetDone"));
                              data.reload();
                            } catch (problem) {
                              setActionError(errorMessage(problem));
                            }
                          }}
                        >
                          {t("homework.resetQuiz")}
                        </Button>
                      )}
                      {row.submissionId !== null && (row.state === "Submitted" || row.state === "Approved") && (
                        <Button variant="ghost" onClick={() => setReviewing(row.submissionId)} aria-label={t("homework.reviewOf", { name: row.studentName })}>
                          {row.state === "Submitted" ? t("homework.grade") : t("homework.view")}
                        </Button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {reviewing !== null && (
        <ReviewDialog
          submissionId={reviewing}
          onClose={() => setReviewing(null)}
          onChanged={(message) => {
            if (message) setToast(message);
            data.reload();
          }}
        />
      )}
      {reopening !== null && (
        <ReopenDialog
          targetId={targetId}
          row={reopening}
          onClose={() => setReopening(null)}
          onDone={() => {
            setReopening(null);
            setToast(t("homework.reopened"));
            data.reload();
          }}
        />
      )}
      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

// E14: a new deadline for one student (for example, with an excuse).
function ReopenDialog({ targetId, row, onClose, onDone }: { targetId: number; row: SubmissionRow; onClose: () => void; onDone: () => void }) {
  const { t, errorMessage } = useI18n();
  const [hours, setHours] = useState("24");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function save() {
    setBusy(true);
    setError(null);
    try {
      await api.reopenHomework(targetId, row.studentId, Number(hours) || 24);
      onDone();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      title={t("homework.reopenFor", { name: row.studentName })}
      onClose={onClose}
      footer={
        <>
          <Button variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button busy={busy} onClick={save}>
            {t("homework.reopen")}
          </Button>
        </>
      }
    >
      {error && <Alert>{error}</Alert>}
      <p className="muted small">{t("homework.reopenHelp")}</p>
      <Field label={t("homework.reopenHours")} type="number" inputMode="numeric" min={1} max={168} value={hours} onChange={(event) => setHours(event.target.value)} />
    </Dialog>
  );
}

function ReviewDialog({ submissionId, onClose, onChanged }: { submissionId: number; onClose: () => void; onChanged: (message: string | null) => void }) {
  const { t, errorMessage } = useI18n();
  const loadReview = useCallback(() => api.getSubmission(submissionId), [submissionId]);
  const loaded = useLoad(loadReview);
  const [review, setReview] = useState<SubmissionReview | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const current = review ?? loaded.data;

  async function run(action: () => Promise<SubmissionReview>, message: string | null) {
    setBusy(true);
    setError(null);
    try {
      setReview(await action());
      onChanged(message);
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      title={current ? t("homework.reviewTitle", { name: current.studentName }) : t("homework.handIns")}
      onClose={onClose}
      footer={
        <>
          <Button variant="ghost" onClick={onClose}>
            {t("common.close")}
          </Button>
          {current?.state === "Submitted" && (
            <Button busy={busy} onClick={() => run(() => api.approveSubmission(submissionId), t("homework.approvedToast"))}>
              {t("homework.approve")}
            </Button>
          )}
        </>
      }
    >
      {error && <Alert>{error}</Alert>}
      {loaded.error !== null && <ErrorState message={errorMessage(loaded.error)} onRetry={loaded.reload} />}
      {current === null && loaded.error === null && <SkeletonRows rows={3} />}
      {current !== null && (
        <>
          <p className="review-total">
            {t("homework.score")}: <strong>{current.score !== null ? `${current.score} / ${current.maxScore}` : t("homework.notYet")}</strong>{" "}
            <HomeworkStateBadge state={current.state} />
          </p>
          <ol className="question-list">
            {current.answers.map((answer, index) => (
              <ReviewItem
                key={answer.questionId}
                number={index + 1}
                answer={answer}
                busy={busy}
                onGrade={(points) => answer.answerId !== null && run(() => api.gradeAnswer(answer.answerId!, points), null)}
                onSuggest={() => api.suggestHomeworkGrade(answer.answerId!)}
              />
            ))}
          </ol>
        </>
      )}
    </Dialog>
  );
}

export function ReviewItem({ number, answer, busy, onGrade, onSuggest }: {
  number: number;
  answer: AnswerReview;
  busy: boolean;
  onGrade: (points: number) => void;
  // Module 6 (A10): asks the AI for a suggested grade. Only a suggestion: the grader saves the grade.
  onSuggest?: () => Promise<{ points: number; reason: string }>;
}) {
  const { t, errorMessage } = useI18n();
  const [points, setPoints] = useState(answer.awardedPoints !== null ? String(answer.awardedPoints) : "");
  const [suggestion, setSuggestion] = useState<{ points: number; reason: string } | null>(answer.aiPoints !== null && answer.aiPoints !== undefined ? { points: answer.aiPoints, reason: answer.aiReason ?? "" } : null);
  const [asking, setAsking] = useState(false);
  const [suggestError, setSuggestError] = useState<string | null>(null);
  const hasAnswer = answer.answerId !== null && (answer.type === "Written" ? !!answer.answerText : answer.photoId !== null);

  async function suggest() {
    if (!onSuggest) return;
    setAsking(true);
    setSuggestError(null);
    try {
      setSuggestion(await onSuggest());
    } catch (problem) {
      setSuggestError(errorMessage(problem));
    } finally {
      setAsking(false);
    }
  }

  return (
    <li className="question-card">
      <div className="question-tags">
        <span className="badge">{t(`bank.type.${answer.type}` as TranslationKey)}</span>
        <span className="muted small">{t("homework.questionNumber", { number: String(number) })}</span>
      </div>
      <p className="question-text">
        <MathText text={answer.text} />
      </p>
      {answer.imageId !== null && <QuestionPicture imageId={answer.imageId} alt={t("bank.picture")} />}

      {answer.type === "MultipleChoice" && (
        <ul className="choice-list">
          {answer.choices.map((choice, index) => (
            <li key={index} className={[choice.isCorrect ? "is-correct" : "", answer.choiceNumber === index + 1 ? "is-chosen" : ""].join(" ").trim() || undefined}>
              <MathText text={choice.text} />
              {answer.choiceNumber === index + 1 && <span className="chosen-mark"> ← {t("homework.studentChose")}</span>}
            </li>
          ))}
        </ul>
      )}
      {answer.type === "TrueFalse" && (
        <p className="small">
          {t("homework.studentAnswer")}: <strong>{answer.trueFalse === null ? t("homework.noAnswer") : answer.trueFalse ? t("bank.true") : t("bank.false")}</strong> ·{" "}
          {t("bank.rightAnswer")}: <strong>{answer.correctAnswer ? t("bank.true") : t("bank.false")}</strong>
        </p>
      )}
      {answer.type === "Written" && (
        <p className="student-answer">{answer.answerText ? <MathText text={answer.answerText} /> : <span className="muted">{t("homework.noAnswer")}</span>}</p>
      )}
      {answer.type === "Photo" &&
        (answer.photoId !== null ? <AuthImage path={`/api/homework/photos/${answer.photoId}`} alt={t("homework.studentPhoto")} /> : <p className="muted">{t("homework.noAnswer")}</p>)}
      {answer.modelAnswer && (
        <p className="small muted">
          {t("bank.modelAnswer")}: <MathText text={answer.modelAnswer} />
        </p>
      )}

      {!answer.gradedAutomatically && onSuggest && hasAnswer && (
        <div className="ai-suggestion" aria-live="polite">
          {suggestion ? (
            <>
              <p>
                <strong>{t("aiGrade.suggested", { points: String(suggestion.points), max: String(answer.points) })}</strong>
              </p>
              {suggestion.reason && <p className="small">{suggestion.reason}</p>}
              <div className="row-actions">
                <Button variant="secondary" onClick={() => setPoints(String(suggestion.points))}>
                  {t("aiGrade.use")}
                </Button>
                <Button variant="ghost" busy={asking} onClick={suggest}>
                  {t("aiGrade.again")}
                </Button>
              </div>
              <p className="field-hint">{t("aiGrade.hint")}</p>
            </>
          ) : (
            <Button variant="ghost" busy={asking} onClick={suggest}>
              ✨ {t("aiGrade.ask")}
            </Button>
          )}
          {suggestError && <p className="field-error" role="alert">{suggestError}</p>}
        </div>
      )}

      <div className="grade-row">
        {answer.gradedAutomatically || answer.answerId === null ? (
          <span>
            {t("homework.points")}: <strong>{answer.awardedPoints ?? 0} / {answer.points}</strong>
          </span>
        ) : (
          <>
            <label htmlFor={`grade-${answer.questionId}`}>{t("homework.gradeOutOf", { max: String(answer.points) })}</label>
            <input
              id={`grade-${answer.questionId}`}
              className="input grade-input"
              type="number"
              inputMode="decimal"
              min={0}
              max={answer.points}
              step={0.5}
              value={points}
              onChange={(event) => setPoints(event.target.value)}
            />
            <Button variant="secondary" busy={busy} disabled={points === "" || Number(points) < 0} onClick={() => onGrade(Number(points))}>
              {t("common.save")}
            </Button>
          </>
        )}
      </div>
    </li>
  );
}
