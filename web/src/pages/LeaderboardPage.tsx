import { useCallback, useState } from "react";
import * as api from "../api/endpoints";
import type { LeaderEntry } from "../api/types";
import { useAuth } from "../auth/AuthContext";
import { AppLayout, PageHeader } from "../components/layouts";
import { useLoad } from "../components/shared";
import { EmptyState, ErrorState, SkeletonRows } from "../components/ui";
import { useI18n } from "../i18n";
import type { TranslationKey } from "../i18n/ar";
import { GRADE_LEVELS, teacherNavItems } from "./teacher/teacherNav";

// Module 7 (docs/14: P4–P7): the top 10 of the year across all groups, the top 3 of each group,
// for this month or the whole term. Students also see their own place.
export function LeaderboardPage() {
  const { t, errorMessage, formatDate } = useI18n();
  const { session } = useAuth();
  const isStudent = session?.activeMembership?.role === "Student";
  const [term, setTerm] = useState(false);
  const [gradeLevel, setGradeLevel] = useState(1);
  const board = useLoad(useCallback(() => (isStudent ? api.getMyPoints(term) : api.getLeaderboard(gradeLevel, term)), [isStudent, term, gradeLevel]));

  if (!session?.activeMembership) {
    return null;
  }
  const navItems = isStudent ? [] : teacherNavItems(session.activeMembership.role, session.activeMembership.permissions);
  const data = board.data;

  return (
    <AppLayout navItems={navItems}>
      <PageHeader title={t("points.title")} subtitle={t("points.subtitle")} />

      <div className="toolbar">
        {!isStudent && (
          <select className="input" aria-label={t("groups.grade")} value={gradeLevel} onChange={(event) => setGradeLevel(Number(event.target.value))}>
            {GRADE_LEVELS.map((grade) => (
              <option key={grade} value={grade}>
                {t(`grade.${grade}` as TranslationKey)}
              </option>
            ))}
          </select>
        )}
        <div className="segmented" role="group" aria-label={t("points.period")}>
          <button type="button" className={!term ? "is-active" : ""} aria-pressed={!term} onClick={() => setTerm(false)}>
            {t("points.month")}
          </button>
          <button type="button" className={term ? "is-active" : ""} aria-pressed={term} onClick={() => setTerm(true)}>
            {t("points.term")}
          </button>
        </div>
      </div>

      {board.error !== null && <ErrorState message={errorMessage(board.error)} onRetry={board.reload} />}
      {board.error === null && data === null && <SkeletonRows />}

      {data && (
        <>
          <p className="muted small">{t("points.range", { from: formatDate(data.from), to: formatDate(data.to) })}</p>

          {data.me && (
            <section className="card my-place" aria-labelledby="my-place-title">
              <h2 id="my-place-title">{t("points.myPlace")}</h2>
              <p className="my-place-numbers">
                <span>
                  <strong>{data.me.points}</strong> {t("points.pointsWord")}
                </span>
                <span>{t("points.rankOf", { rank: String(data.me.rank), of: String(data.me.of) })}</span>
                <span>{t("points.groupRankOf", { rank: String(data.me.groupRank), of: String(data.me.groupOf) })}</span>
              </p>
              <p className="field-hint">{t("points.howHint")}</p>
            </section>
          )}

          <section className="card" aria-labelledby="top-title">
            <h2 id="top-title">{t("points.top10")}</h2>
            {data.top.length === 0 ? <EmptyState message={t("points.empty")} /> : <Leaders entries={data.top} showGroup />}
          </section>

          <section className="card" aria-labelledby="groups-title">
            <h2 id="groups-title">{t("points.top3")}</h2>
            <div className="leader-groups">
              {data.groups.map((group) => (
                <div key={group.groupId} className="leader-group">
                  <h3>{group.groupName}</h3>
                  {group.top.length === 0 ? <p className="muted small">{t("points.empty")}</p> : <Leaders entries={group.top} />}
                </div>
              ))}
            </div>
          </section>
        </>
      )}
    </AppLayout>
  );
}

function Leaders({ entries, showGroup = false }: { entries: LeaderEntry[]; showGroup?: boolean }) {
  const { t } = useI18n();
  return (
    <ol className="leader-list">
      {entries.map((entry) => (
        <li key={entry.studentId} className={entry.rank <= 3 ? `leader leader-${entry.rank}` : "leader"}>
          <span className="leader-rank" aria-label={t("points.rank", { rank: String(entry.rank) })}>
            {entry.rank}
          </span>
          <span className="leader-name">
            {entry.studentName}
            {showGroup && <span className="muted small"> · {entry.groupName}</span>}
          </span>
          <span className="leader-points">
            {entry.points} {t("points.pointsWord")}
          </span>
        </li>
      ))}
    </ol>
  );
}
