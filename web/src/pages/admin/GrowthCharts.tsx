import { useState } from "react";
import type { GrowthMonth } from "../../api/types";
import { useI18n } from "../../i18n";

// Module 11 (docs/16: O2): the last 12 months. Two measures, so two charts (never two scales on one).
export function GrowthCharts({ months }: { months: GrowthMonth[] }) {
  const { t } = useI18n();
  return (
    <section className="card" aria-labelledby="growth-title">
      <h2 id="growth-title">{t("growth.title")}</h2>
      <MonthBars title={t("growth.students")} rows={months.map((m) => ({ month: m.month, count: m.newStudents }))} />
      <MonthBars title={t("growth.codes")} rows={months.map((m) => ({ month: m.month, count: m.paidCodes }))} />
    </section>
  );
}

function MonthBars({ title, rows }: { title: string; rows: { month: string; count: number }[] }) {
  const { language } = useI18n();
  const [active, setActive] = useState<number | null>(null);
  const max = Math.max(1, ...rows.map((row) => row.count));
  const name = (value: string, long: boolean) =>
    new Date(`${value}T00:00:00Z`).toLocaleDateString(language === "ar" ? "ar-EG" : "en-GB", { month: long ? "long" : "short", ...(long ? { year: "numeric" as const } : {}), timeZone: "UTC" });

  return (
    <div className="week-chart">
      <h3>{title}</h3>
      <div className="week-bars" aria-hidden="true">
        {rows.map((row, index) => (
          <div key={row.month} className="week-slot" onMouseEnter={() => setActive(index)} onMouseLeave={() => setActive(null)}>
            {active === index && (
              <span className="week-tooltip">
                <strong>{row.count}</strong> · {name(row.month, true)}
              </span>
            )}
            <span className="week-bar" style={{ height: `${(row.count / max) * 100}%` }} />
          </div>
        ))}
      </div>
      <div className="week-axis" aria-hidden="true">
        {rows.map((row) => <span key={row.month}>{name(row.month, false)}</span>)}
      </div>
      <details>
        <summary>{title}</summary>
        <table className="table">
          <tbody>
            {[...rows].reverse().map((row) => (
              <tr key={row.month}>
                <th scope="row">{name(row.month, true)}</th>
                <td>{row.count}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
    </div>
  );
}
