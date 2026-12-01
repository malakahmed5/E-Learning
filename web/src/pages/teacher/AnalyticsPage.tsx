import { useCallback, useEffect, useState } from "react";
import * as api from "../../api/endpoints";
import type { PointsSettings } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { MathText } from "../../components/MathText";
import { useLoad } from "../../components/shared";
import { Button, ErrorState, Field, SkeletonRows } from "../../components/ui";
import { useI18n } from "../../i18n";
import { teacherNavItems } from "./teacherNav";

function monthValue(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}`;
}

// Module 7 (docs/14: P8, P9): the teacher's month at a glance. Teacher only (it shows money).
export function AnalyticsPage() {
  const { t, errorMessage } = useI18n();
  const { session } = useAuth();
  const [month, setMonth] = useState(monthValue(new Date()));
  const data = useLoad(useCallback(() => api.getAnalytics(month), [month]));

  if (!session?.activeMembership) {
    return null;
  }
  const a = data.data;

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader title={t("analytics.title")} subtitle={t("analytics.subtitle")} />
      <div className="toolbar">
        <label className="field-inline">
          <span>{t("analytics.month")}</span>
          <input className="input" type="month" value={month} onChange={(event) => event.target.value && setMonth(event.target.value)} />
        </label>
      </div>
      {data.error !== null && <ErrorState message={errorMessage(data.error)} onRetry={data.reload} />}
      {data.error === null && a === null && <SkeletonRows rows={6} />}

      {a && (
        <>
          <section className="card" aria-labelledby="follow-title">
            <h2 id="follow-title">{t("analytics.followUp")}</h2>
            {a.followUp.length === 0 ? (
              <p className="muted">{t("analytics.followUpNone")}</p>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th scope="col">{t("analytics.student")}</th>
                      <th scope="col">{t("analytics.group")}</th>
                      <th scope="col">{t("analytics.reasons")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {a.followUp.map((item) => (
                      <tr key={item.studentId}>
                        <td>{item.studentName}</td>
                        <td>{item.groupName}</td>
                        <td>
                          <div className="reason-badges">
                            {item.absencesInARow > 0 && <span className="badge badge-danger">{t("analytics.absentInARow", { count: String(item.absencesInARow) })}</span>}
                            {item.missedHomeworks > 0 && <span className="badge badge-warning">{t("analytics.missedHomework", { count: String(item.missedHomeworks) })}</span>}
                            {item.gradesDropped && <span className="badge badge-warning">{t("analytics.gradesDropped")}</span>}
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section className="card" aria-labelledby="attendance-title">
            <h2 id="attendance-title">{t("analytics.attendance")}</h2>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">{t("analytics.group")}</th>
                    <th scope="col">{t("analytics.lessons")}</th>
                    <th scope="col">{t("analytics.present")}</th>
                    <th scope="col">{t("analytics.late")}</th>
                    <th scope="col">{t("analytics.absent")}</th>
                    <th scope="col">{t("analytics.rate")}</th>
                  </tr>
                </thead>
                <tbody>
                  {a.attendance.map((g) => (
                    <tr key={g.groupId}>
                      <td>{g.groupName}</td>
                      <td>{g.lessons}</td>
                      <td>{g.present + g.madeUp}</td>
                      <td>{g.late}</td>
                      <td>{g.absent}</td>
                      <td>
                        <RateBar value={g.lessons === 0 ? null : g.rate} label={t("analytics.rateOf", { group: g.groupName })} />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {a.mostAbsent.length > 0 && (
              <>
                <h3>{t("analytics.mostAbsent")}</h3>
                <ul className="plain-list">
                  {a.mostAbsent.map((s) => (
                    <li key={s.studentId}>
                      {s.studentName} <span className="muted small">· {s.groupName}</span> — {t("analytics.times", { count: String(s.count) })}
                    </li>
                  ))}
                </ul>
              </>
            )}
          </section>

          <section className="card" aria-labelledby="money-title">
            <h2 id="money-title">{t("analytics.money")}</h2>
            <p className="muted small">{a.paymentMode === "PerLesson" ? t("analytics.perLesson") : t("analytics.perMonth")}</p>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">{t("analytics.group")}</th>
                    <th scope="col">{t("analytics.students")}</th>
                    <th scope="col">{t("analytics.paid")}</th>
                    <th scope="col">{t("analytics.unpaid")}</th>
                  </tr>
                </thead>
                <tbody>
                  {a.money.map((g) => (
                    <tr key={g.groupId}>
                      <td>{g.groupName}</td>
                      <td>{g.students}</td>
                      <td>{g.paid}</td>
                      <td>{g.unpaid > 0 ? <span className="badge badge-warning">{g.unpaid}</span> : 0}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {a.unpaid.length > 0 && (
              <details>
                <summary>{t("analytics.unpaidList", { count: String(a.unpaid.length) })}</summary>
                <ul className="plain-list">
                  {a.unpaid.map((s) => (
                    <li key={s.studentId}>
                      {s.studentName} <span className="muted small">· {s.groupName}</span>
                      {a.paymentMode === "PerLesson" && <> — {t("analytics.unpaidLessons", { count: String(s.count) })}</>}
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </section>

          <section className="card" aria-labelledby="grades-title">
            <h2 id="grades-title">{t("analytics.grades")}</h2>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">{t("analytics.group")}</th>
                    <th scope="col">{t("analytics.homeworkAverage")}</th>
                    <th scope="col">{t("analytics.examAverage")}</th>
                  </tr>
                </thead>
                <tbody>
                  {a.grades.map((g) => (
                    <tr key={g.groupId}>
                      <td>{g.groupName}</td>
                      <td>
                        <RateBar value={g.homeworkAverage} label={t("analytics.homeworkAverageOf", { group: g.groupName })} />
                      </td>
                      <td>
                        <RateBar value={g.examAverage} label={t("analytics.examAverageOf", { group: g.groupName })} />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <h3>{t("analytics.weakQuestions")}</h3>
            {a.weakQuestions.length === 0 ? (
              <p className="muted small">{t("analytics.notEnough")}</p>
            ) : (
              <ol className="weak-list">
                {a.weakQuestions.map((q) => (
                  <li key={q.questionId}>
                    <MathText text={q.text} />
                    <span className="muted small">
                      {" "}
                      · {[q.chapterName, q.topicName].filter(Boolean).join(" / ")} · {t("analytics.weakRate", { rate: String(q.rate), answers: String(q.answers) })}
                    </span>
                  </li>
                ))}
              </ol>
            )}
            <h3>{t("analytics.weakTopics")}</h3>
            {a.weakTopics.length === 0 ? (
              <p className="muted small">{t("analytics.notEnough")}</p>
            ) : (
              <ul className="plain-list">
                {a.weakTopics.map((topic) => (
                  <li key={topic.name}>
                    {topic.name} — {t("analytics.weakRate", { rate: String(topic.rate), answers: String(topic.answers) })}
                  </li>
                ))}
              </ul>
            )}
          </section>
        </>
      )}

      <PointsSettingsCard />
    </AppLayout>
  );
}

// A percentage with a thin bar; the number is always written next to it.
function RateBar({ value, label }: { value: number | null; label: string }) {
  if (value === null) return <span className="muted">—</span>;
  return (
    <span className="rate-bar">
      <span className="rate-track" role="meter" aria-label={label} aria-valuemin={0} aria-valuemax={100} aria-valuenow={value}>
        <span className={value < 50 ? "rate-fill is-low" : "rate-fill"} style={{ width: `${value}%` }} />
      </span>
      <span className="rate-number">{value}%</span>
    </span>
  );
}

// P2, P9: point values and the follow-up lines, set by the teacher.
function PointsSettingsCard() {
  const { t, errorMessage } = useI18n();
  const [values, setValues] = useState<PointsSettings | null>(null);
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    // A late answer must not put the saved values back over what the teacher already typed.
    let active = true;
    api.getPointsSettings().then((loaded) => active && setValues(loaded)).catch((problem) => active && setError(errorMessage(problem)));
    return () => {
      active = false;
    };
  }, [errorMessage]);

  if (!values) return error ? <p className="field-error">{error}</p> : null;

  const field = (key: keyof PointsSettings, label: string, max: number) => (
    <Field
      label={label}
      type="number"
      inputMode="numeric"
      min={0}
      max={max}
      value={String(values[key])}
      onChange={(event) => setValues({ ...values, [key]: Number(event.target.value) })}
    />
  );

  async function save() {
    if (!values) return;
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      setValues(await api.setPointsSettings(values));
      setMessage(t("bank.saved"));
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <section className="card" aria-labelledby="points-settings-title">
      <h2 id="points-settings-title">{t("points.settingsTitle")}</h2>
      <p className="muted small">{t("points.settingsHint")}</p>
      <div className="form-row">
        {field("attendancePoints", t("points.attendancePoints"), 100)}
        {field("homeworkOnTimePoints", t("points.homeworkOnTimePoints"), 100)}
        {field("homeworkMarkPoints", t("points.homeworkMarkPoints"), 100)}
        {field("examMarkPoints", t("points.examMarkPoints"), 1000)}
      </div>
      <h3>{t("points.followUpTitle")}</h3>
      <div className="form-row">
        {field("followUpAbsencesInARow", t("points.followUpAbsences"), 20)}
        {field("followUpMissedHomeworks", t("points.followUpHomeworks"), 20)}
        {field("followUpGradePercent", t("points.followUpPercent"), 100)}
      </div>
      <Button variant="secondary" busy={busy} onClick={save}>
        {t("common.save")}
      </Button>
      {message && <p className="small" role="status">{message}</p>}
      {error && <p className="field-error" role="alert">{error}</p>}
    </section>
  );
}

