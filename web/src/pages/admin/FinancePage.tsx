import { useCallback, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { Expense } from "../../api/types";
import { AppLayout, PageHeader } from "../../components/layouts";
import { useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import { adminNavItems } from "./adminNav";

// Today in Egypt, "2026-12-03".
const egyptToday = () => new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Cairo" }).format(new Date());

// Module 11 (docs/16: O5-O7): the owner's money, month by month.
export function FinancePage() {
  const { t, errorMessage, formatDate, language } = useI18n();
  const [month, setMonth] = useState(egyptToday().slice(0, 7));
  const finance = useLoad(useCallback(() => api.getFinance(month), [month]));
  const [date, setDate] = useState(egyptToday());
  const [title, setTitle] = useState("");
  const [amount, setAmount] = useState("");
  const [deleting, setDeleting] = useState<Expense | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  const locale = language === "ar" ? "ar-EG" : "en-GB";
  const money = new Intl.NumberFormat(locale, { style: "currency", currency: "EGP", maximumFractionDigits: 2 });
  const monthName = (value: string) => new Date(`${value}T00:00:00Z`).toLocaleDateString(locale, { month: "long", year: "numeric", timeZone: "UTC" });
  const ready = title.trim().length >= 2 && Number(amount) > 0 && date !== "";

  async function run(action: () => Promise<unknown>, message: string) {
    setBusy(true);
    setError(null);
    try {
      await action();
      setToast(message);
      finance.reload();
      return true;
    } catch (problem) {
      setError(errorMessage(problem));
      return false;
    } finally {
      setBusy(false);
    }
  }

  async function add(event: FormEvent) {
    event.preventDefault();
    if (await run(() => api.addExpense({ date, title: title.trim(), amount: Number(amount) }), t("finance.added"))) {
      setTitle("");
      setAmount("");
    }
  }

  const data = finance.data;
  return (
    <AppLayout navItems={adminNavItems}>
      <PageHeader title={t("finance.title")} subtitle={t("finance.subtitle")} />
      <div className="toolbar">
        <label className="field-inline">
          <span>{t("analytics.month")}</span>
          <input className="input" type="month" value={month} onChange={(event) => event.target.value && setMonth(event.target.value)} />
        </label>
      </div>
      {error && <Alert>{error}</Alert>}
      {finance.error !== null && <ErrorState message={errorMessage(finance.error)} onRetry={finance.reload} />}
      {finance.error === null && data === null && <SkeletonRows rows={5} />}

      {data && (
        <>
          <section className="stat-grid dashboard-tiles" aria-label={t("finance.summary")}>
            {[
              { label: t("finance.income"), value: money.format(data.income), note: t("finance.codes", { count: String(data.paidCodes) }) },
              { label: t("finance.expenses"), value: money.format(data.expenses) },
              { label: t("finance.net"), value: money.format(data.net) },
            ].map((tile) => (
              <div key={tile.label} className="stat-card">
                <span className="muted small">{tile.label}</span>
                <strong className="stat-value">{tile.value}</strong>
                {tile.note && <span className="muted small">{tile.note}</span>}
              </div>
            ))}
          </section>
          <p className="field-hint">{t("finance.hint")}</p>

          <section className="card" aria-labelledby="finance-teachers">
            <h2 id="finance-teachers">{t("finance.teachers")}</h2>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">{t("ai.teacher")}</th>
                    <th scope="col">{t("finance.allStudents")}</th>
                    <th scope="col">{t("finance.newStudents")}</th>
                    <th scope="col">{t("finance.codesUsed")}</th>
                    <th scope="col">{t("finance.income")}</th>
                  </tr>
                </thead>
                <tbody>
                  {data.teachers.map((row) => (
                    <tr key={row.tenantId}>
                      <td><Link to={`/admin/teacher/${row.tenantId}`}><strong>{row.displayName}</strong></Link></td>
                      <td>{row.students}</td>
                      <td>{row.newStudents}</td>
                      <td>{row.paidCodes}</td>
                      <td>{money.format(row.income)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          <section className="card" aria-labelledby="finance-expenses">
            <h2 id="finance-expenses">{t("finance.expenses")}</h2>
            <form onSubmit={add} noValidate>
              <div className="form-row">
                <Field label={t("finance.date")} type="date" value={date} onChange={(event) => setDate(event.target.value)} />
                <Field label={t("finance.what")} value={title} maxLength={150} placeholder={t("finance.whatExample")} onChange={(event) => setTitle(event.target.value)} />
                <Field label={t("finance.amount")} type="number" inputMode="decimal" min={0} step="0.01" value={amount} onChange={(event) => setAmount(event.target.value)} />
              </div>
              <Button type="submit" busy={busy && !deleting} disabled={!ready}>{t("finance.add")}</Button>
            </form>
            {data.expenseList.length === 0 ? (
              <EmptyState message={t("finance.noExpenses")} />
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th scope="col">{t("finance.date")}</th>
                      <th scope="col">{t("finance.what")}</th>
                      <th scope="col">{t("finance.amount")}</th>
                      <th scope="col">{t("common.actions")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.expenseList.map((expense) => (
                      <tr key={expense.id}>
                        <td>{formatDate(expense.date)}</td>
                        <td>{expense.title}</td>
                        <td>{money.format(expense.amount)}</td>
                        <td>
                          <Button variant="ghost" onClick={() => setDeleting(expense)} aria-label={t("finance.deleteItem", { title: expense.title })}>
                            {t("common.delete")}
                          </Button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section className="card" aria-labelledby="finance-months">
            <h2 id="finance-months">{t("finance.year")}</h2>
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">{t("analytics.month")}</th>
                    <th scope="col">{t("finance.income")}</th>
                    <th scope="col">{t("finance.expenses")}</th>
                    <th scope="col">{t("finance.net")}</th>
                  </tr>
                </thead>
                <tbody>
                  {[...data.months].reverse().map((row) => (
                    <tr key={row.month}>
                      <th scope="row">{monthName(row.month)}</th>
                      <td>{money.format(row.income)}</td>
                      <td>{money.format(row.expenses)}</td>
                      <td>{money.format(row.net)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </>
      )}

      {deleting && (
        <ConfirmDialog
          title={t("finance.deleteTitle")}
          body={t("finance.deleteBody", { title: deleting.title, amount: money.format(deleting.amount) })}
          confirmLabel={t("common.delete")}
          danger
          busy={busy}
          onCancel={() => setDeleting(null)}
          onConfirm={async () => {
            await run(() => api.deleteExpense(deleting.id), t("finance.deleted"));
            setDeleting(null);
          }}
        />
      )}
      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}
