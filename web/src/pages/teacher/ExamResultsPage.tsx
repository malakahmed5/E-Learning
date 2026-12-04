import { useCallback, useState } from "react";
import { Link, useParams } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { AttemptReview } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { PdfViewer } from "../../components/PdfViewer";
import { useLoad } from "../../components/shared";
import { Alert, Button, Dialog, EmptyState, ErrorState, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import { HomeworkStateBadge, ReviewItem } from "./HomeworkSubmissionsPage";
import { teacherNavItems } from "./teacherNav";

// One exam: every student's result, grading and approval, the times a student left the page, and the honour board.
export function ExamResultsPage() {
  const { t, errorMessage, formatDateTime } = useI18n();
  const { session } = useAuth();
  const examId = Number(useParams().examId);
  const [reviewing, setReviewing] = useState<number | null>(null);
  const [showPaper, setShowPaper] = useState(false);
  const loadPaper = useCallback(() => api.examPaperUrl(examId), [examId]);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  const results = useLoad(useCallback(() => api.getExamResults(examId), [examId]));
  const honour = useLoad(useCallback(() => api.getExamHonour(examId), [examId]));

  if (!session?.activeMembership) {
    return null;
  }
  const exam = results.data?.exam;

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader
        title={exam?.title ?? t("exams.results")}
        subtitle={exam ? t("exams.when", { from: formatDateTime(exam.startsAt), to: formatDateTime(exam.endsAt) }) : undefined}
        action={
          <div className="row-actions">
            {exam?.hasPaper && (
              <Button variant="secondary" onClick={() => setShowPaper((shown) => !shown)} aria-expanded={showPaper}>
                {showPaper ? t("paper.hide") : t("paper.show")}
              </Button>
            )}
            <Link className="btn btn-secondary" to="/exams">
              {t("exams.back")}
            </Link>
          </div>
        }
      />
      {showPaper && exam?.hasPaper && <PdfViewer load={loadPaper} title={t("paper.title")} />}

      <section className="card">
        {results.error !== null && <ErrorState message={errorMessage(results.error)} onRetry={results.reload} />}
        {results.error === null && results.data === null && <SkeletonRows />}
        {results.data !== null && results.data.rows.length === 0 && <EmptyState message={t("homework.noStudents")} />}
        {results.data !== null && results.data.rows.length > 0 && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("students.name")}</th>
                  <th scope="col">{t("homework.stateLabel")}</th>
                  <th scope="col">{t("homework.score")}</th>
                  <th scope="col">{t("exams.leftPage")}</th>
                  <th scope="col">{t("common.actions")}</th>
                </tr>
              </thead>
              <tbody>
                {results.data.rows.map((row) => (
                  <tr key={row.studentId}>
                    <th scope="row" className="board-name">
                      {row.studentName}
                      <div className="muted small">{row.groupName}</div>
                    </th>
                    <td>
                      <HomeworkStateBadge state={row.state} />
                      {row.timedOut && <div className="muted small">{t("exams.timedOut")}</div>}
                      {row.ungraded > 0 && <div className="muted small">{t("homework.ungraded", { count: String(row.ungraded) })}</div>}
                      {row.attempts > 1 && <div className="muted small">{t("exams.attemptsCount", { count: String(row.attempts) })}</div>}
                    </td>
                    <td>{row.score !== null ? `${row.score} / ${row.maxScore}` : row.state === "Missed" ? `0 / ${row.maxScore}` : "—"}</td>
                    <td>{row.leftPageCount > 0 ? <span className="badge badge-warning">{t("exams.leftTimes", { count: String(row.leftPageCount) })}</span> : "—"}</td>
                    <td>
                      {row.attemptId !== null && (
                        <Button variant="ghost" onClick={() => setReviewing(row.attemptId)} aria-label={t("homework.reviewOf", { name: row.studentName })}>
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

      <section className="card" aria-labelledby="honour-title">
        <h2 id="honour-title">{t("exams.honour")}</h2>
        {honour.data !== null && honour.data.length === 0 && <p className="muted">{t("exams.honourEmpty")}</p>}
        {honour.data !== null && honour.data.length > 0 && (
          <ol className="honour-list">
            {honour.data.map((entry, index) => (
              <li key={index}>
                <span className="honour-rank">{entry.rank}</span> {entry.studentName}{" "}
                <span className="muted small">
                  {entry.score} / {entry.maxScore}
                </span>
              </li>
            ))}
          </ol>
        )}
      </section>

      {reviewing !== null && (
        <AttemptDialog
          attemptId={reviewing}
          onClose={() => setReviewing(null)}
          onChanged={(message) => {
            if (message) setToast(message);
            results.reload();
            honour.reload();
          }}
        />
      )}
      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

function AttemptDialog({ attemptId, onClose, onChanged }: { attemptId: number; onClose: () => void; onChanged: (message: string | null) => void }) {
  const { t, errorMessage, formatDateTime } = useI18n();
  const loaded = useLoad(useCallback(() => api.getExamAttempt(attemptId), [attemptId]));
  const [review, setReview] = useState<AttemptReview | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const current = review ?? loaded.data;

  async function run(action: () => Promise<AttemptReview>, message: string | null) {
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
      title={current ? t("homework.reviewTitle", { name: current.studentName }) : t("exams.results")}
      onClose={onClose}
      footer={
        <>
          <Button variant="ghost" onClick={onClose}>
            {t("common.close")}
          </Button>
          {current?.state === "Submitted" && (
            <Button busy={busy} onClick={() => run(() => api.approveExamAttempt(attemptId), t("homework.approvedToast"))}>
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
          {current.timedOut && <p className="muted small">{t("exams.timedOutNote")}</p>}
          {current.leftPageCount > 0 && (
            <Alert kind="info">
              {t("exams.leftPageNote", { count: String(current.leftPageCount) })} {current.leftAt.map((time) => formatDateTime(time)).join("، ")}
            </Alert>
          )}
          <ol className="question-list">
            {current.answers.map((answer, index) => (
              <ReviewItem
                key={answer.questionId}
                number={index + 1}
                answer={answer}
                busy={busy}
                onGrade={(points) => answer.answerId !== null && run(() => api.gradeExamAnswer(answer.answerId!, points), null)}
                onSuggest={() => api.suggestExamGrade(answer.answerId!)}
              />
            ))}
          </ol>
        </>
      )}
    </Dialog>
  );
}
