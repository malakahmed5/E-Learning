import { useCallback } from "react";
import { Link } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { HomeworkState, MyHomeworkItem } from "../../api/types";
import { useLoad } from "../../components/shared";
import { ErrorState, SkeletonRows } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";

// The student's homework on the home page (no equation library here: the list shows titles only).
export function MyHomeworkList() {
  const { t, errorMessage, formatDate, formatDateTime } = useI18n();
  const homework = useLoad(useCallback(() => api.listMyHomework(), []));

  // An ended subscription shows its own message in the subscription card above.
  const blocked = (homework.error as { code?: string } | null)?.code === "Subscription.Required";

  return (
    <section className="card" aria-labelledby="my-homework-title">
      <h2 id="my-homework-title">{t("myHomework.title")}</h2>
      {blocked && <p className="muted">{t("myHomework.needSubscription")}</p>}
      {homework.error !== null && !blocked && <ErrorState message={errorMessage(homework.error)} onRetry={homework.reload} />}
      {homework.error === null && homework.data === null && <SkeletonRows rows={2} />}
      {homework.data !== null && homework.data.length === 0 && <p className="muted">{t("myHomework.empty")}</p>}
      {homework.data !== null && homework.data.length > 0 && (
        <ul className="my-homework-list">
          {homework.data.map((item) => (
            <li key={item.targetId} className={`my-homework is-${item.state.toLowerCase()}`}>
              <div>
                <strong>{item.title}</strong>
                <div className="muted small">{describe(item)}</div>
              </div>
              <div className="my-homework-side">
                <StateBadge state={item.state} />
                {item.state !== "Upcoming" && (
                  <Link className={item.state === "Open" ? "btn btn-primary btn-small" : "btn btn-ghost btn-small"} to={`/my/homework/${item.targetId}`}>
                    {item.state === "Open" ? t("myHomework.solve") : t("myHomework.view")}
                  </Link>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}
    </section>
  );

  function describe(item: MyHomeworkItem): string {
    switch (item.state) {
      case "Upcoming":
        return t("myHomework.opensAt", { time: formatDateTime(item.opensAt) });
      case "Open":
        return t("myHomework.closesAt", { time: formatDateTime(item.closesAt), answered: String(item.answered), total: String(item.questionCount) });
      case "Approved":
        return t("myHomework.scored", { score: String(item.score ?? 0), max: String(item.maxScore) });
      case "Missed":
        return t("myHomework.missed", { date: formatDate(item.lessonDate) });
      default:
        return t("myHomework.waitingGrade");
    }
  }
}

export function StateBadge({ state }: { state: HomeworkState }) {
  const { t } = useI18n();
  const kind = state === "Approved" ? "badge-success" : state === "Submitted" ? "badge-info" : state === "Missed" ? "badge-danger" : state === "Open" ? "badge-warning" : "badge-muted";
  return <span className={`badge ${kind}`}>{t(`homework.state.${state}` as TranslationKey)}</span>;
}
