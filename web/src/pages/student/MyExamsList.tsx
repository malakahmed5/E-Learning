import { useCallback, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { HonourEntry, MyExamItem } from "../../api/types";
import { useLoad } from "../../components/shared";
import { Alert, Button, ErrorState, SkeletonRows } from "../../components/ui";
import { useI18n } from "../../i18n";
import { StateBadge } from "./MyHomeworkList";

// The student's exams on the home page (no equation library here).
export function MyExamsList() {
  const { t, errorMessage, formatDateTime } = useI18n();
  const navigate = useNavigate();
  const exams = useLoad(useCallback(() => api.listMyExams(), []));
  const [busy, setBusy] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [honour, setHonour] = useState<{ examId: number; entries: HonourEntry[] } | null>(null);

  const blocked = (exams.error as { code?: string } | null)?.code === "Subscription.Required";
  if (blocked) {
    return null;
  }

  async function start(exam: MyExamItem) {
    setBusy(exam.examId);
    setError(null);
    try {
      const session = await api.startExam(exam.examId);
      navigate(`/my/exams/attempts/${session.attemptId}`);
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(null);
    }
  }

  async function showHonour(examId: number) {
    setError(null);
    try {
      setHonour({ examId, entries: await api.getMyExamHonour(examId) });
    } catch (problem) {
      setError(errorMessage(problem));
    }
  }

  return (
    <section className="card" aria-labelledby="my-exams-title">
      <h2 id="my-exams-title">{t("myExams.title")}</h2>
      {error && <Alert>{error}</Alert>}
      {exams.error !== null && <ErrorState message={errorMessage(exams.error)} onRetry={exams.reload} />}
      {exams.error === null && exams.data === null && <SkeletonRows rows={2} />}
      {exams.data !== null && exams.data.length === 0 && <p className="muted">{t("myExams.empty")}</p>}
      {exams.data !== null && exams.data.length > 0 && (
        <ul className="my-homework-list">
          {exams.data.map((exam) => (
            <li key={exam.examId} className="my-homework">
              <div>
                <strong>{exam.title}</strong>
                <div className="muted small">
                  {exam.state === "Upcoming"
                    ? t("myExams.startsAt", { time: formatDateTime(exam.startsAt), minutes: String(exam.durationMinutes) })
                    : t("myExams.until", { time: formatDateTime(exam.endsAt), minutes: String(exam.durationMinutes) })}
                  {exam.bestScore !== null && <> · {t("myHomework.scored", { score: String(exam.bestScore), max: String(exam.maxScore) })}</>}
                </div>
              </div>
              <div className="my-homework-side">
                <StateBadge state={exam.state} />
                {exam.openAttemptId !== null && (
                  <Link className="btn btn-primary btn-small" to={`/my/exams/attempts/${exam.openAttemptId}`}>
                    {t("myExams.continue")}
                  </Link>
                )}
                {exam.canStart && (
                  <Button busy={busy === exam.examId} onClick={() => start(exam)}>
                    {exam.attemptsUsed === 0 ? t("myExams.start") : t("myExams.again", { number: String(exam.attemptsUsed + 1), max: String(exam.maxAttempts) })}
                  </Button>
                )}
                {exam.lastAttemptId !== null && exam.openAttemptId === null && (
                  <Link className="btn btn-ghost btn-small" to={`/my/exams/attempts/${exam.lastAttemptId}`}>
                    {t("myHomework.view")}
                  </Link>
                )}
                {new Date(exam.endsAt).getTime() < Date.now() && (
                  <Button variant="ghost" onClick={() => showHonour(exam.examId)}>
                    {t("exams.honour")}
                  </Button>
                )}
              </div>
              {honour?.examId === exam.examId && (
                <div className="honour-inline">
                  {honour.entries.length === 0 ? (
                    <p className="muted small">{t("exams.honourEmpty")}</p>
                  ) : (
                    <ol className="honour-list">
                      {honour.entries.map((entry, index) => (
                        <li key={index}>
                          <span className="honour-rank">{entry.rank}</span> {entry.studentName}{" "}
                          <span className="muted small">
                            {entry.score} / {entry.maxScore}
                          </span>
                        </li>
                      ))}
                    </ol>
                  )}
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}
