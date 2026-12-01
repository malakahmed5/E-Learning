import { useCallback, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import type { MessagePlan, MessageTeacher } from "../../api/types";
import { AppLayout, PageHeader } from "../../components/layouts";
import { CheckboxField, SelectField, useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import { adminNavItems } from "./adminNav";

// Module 8 (docs/15: W3–W5): the owner's WhatsApp packages, turned on per teacher until Paymob is ready.
export function MessagePlansPage() {
  const { t, errorMessage, formatDate } = useI18n();
  const plans = useLoad(useCallback(() => api.listMessagePlans(), []));
  const teachers = useLoad(useCallback(() => api.listMessageTeachers(), []));
  const [editing, setEditing] = useState<MessagePlan | "new" | null>(null);
  const [activating, setActivating] = useState<MessageTeacher | null>(null);
  const [stopping, setStopping] = useState<MessageTeacher | null>(null);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  function reload() {
    plans.reload();
    teachers.reload();
  }

  async function stop() {
    if (!stopping) return;
    setBusy(true);
    setActionError(null);
    try {
      await api.stopMessagePlan(stopping.tenantId);
      setToast(t("ai.stopped"));
      reload();
    } catch (problem) {
      setActionError(errorMessage(problem));
    } finally {
      setBusy(false);
      setStopping(null);
    }
  }

  const activePlans = (plans.data ?? []).filter((plan) => plan.isActive);

  return (
    <AppLayout navItems={adminNavItems}>
      <PageHeader title={t("wa.adminTitle")} subtitle={t("wa.adminSubtitle")} action={<Button onClick={() => setEditing("new")}>{t("ai.newPlan")}</Button>} />
      {actionError && <Alert>{actionError}</Alert>}

      <section className="card" aria-labelledby="wa-plans-title">
        <h2 id="wa-plans-title">{t("ai.plans")}</h2>
        {plans.error !== null && <ErrorState message={errorMessage(plans.error)} onRetry={plans.reload} />}
        {plans.error === null && plans.data === null && <SkeletonRows rows={2} />}
        {plans.data !== null && plans.data.length === 0 && <EmptyState message={t("ai.noPlans")} />}
        {plans.data !== null && plans.data.length > 0 && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("ai.planName")}</th>
                  <th scope="col">{t("ai.price")}</th>
                  <th scope="col">{t("wa.messagesPerMonth")}</th>
                  <th scope="col">{t("ai.activeTeachers")}</th>
                  <th scope="col">{t("common.actions")}</th>
                </tr>
              </thead>
              <tbody>
                {plans.data.map((plan) => (
                  <tr key={plan.id}>
                    <td>
                      <strong>{plan.name}</strong> {!plan.isActive && <span className="badge badge-muted">{t("ai.hidden")}</span>}
                    </td>
                    <td>{t("ai.pricePerMonth", { price: String(plan.price) })}</td>
                    <td>{plan.messagesPerMonth}</td>
                    <td>{plan.activeTeachers}</td>
                    <td>
                      <Button variant="ghost" onClick={() => setEditing(plan)} aria-label={t("ai.editPlan", { name: plan.name })}>
                        {t("common.edit")}
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="card" aria-labelledby="wa-teachers-title">
        <h2 id="wa-teachers-title">{t("ai.teachers")}</h2>
        <p className="muted small">{t("ai.teachersHint")}</p>
        {teachers.error !== null && <ErrorState message={errorMessage(teachers.error)} onRetry={teachers.reload} />}
        {teachers.error === null && teachers.data === null && <SkeletonRows />}
        {teachers.data !== null && teachers.data.length > 0 && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("ai.teacher")}</th>
                  <th scope="col">{t("ai.currentPlan")}</th>
                  <th scope="col">{t("ai.used")}</th>
                  <th scope="col">{t("common.actions")}</th>
                </tr>
              </thead>
              <tbody>
                {teachers.data.map((teacher) => (
                  <tr key={teacher.tenantId}>
                    <td>
                      <strong>{teacher.displayName}</strong>
                      <div className="muted small">{teacher.slug}</div>
                    </td>
                    <td>
                      {teacher.current ? (
                        <>
                          {teacher.current.planName}
                          <div className="muted small">{t("ai.until", { date: formatDate(teacher.current.endsAt) })}</div>
                        </>
                      ) : (
                        <span className="muted">{t("ai.none")}</span>
                      )}
                    </td>
                    <td className="small">{teacher.current && t("wa.used", { used: String(teacher.current.messagesUsed), limit: String(teacher.current.messagesLimit) })}</td>
                    <td>
                      <div className="row-actions">
                        <Button variant="secondary" onClick={() => setActivating(teacher)} disabled={activePlans.length === 0} aria-label={t("ai.activateFor", { name: teacher.displayName })}>
                          {t("ai.activate")}
                        </Button>
                        {teacher.current && (
                          <Button variant="ghost" onClick={() => setStopping(teacher)} aria-label={t("ai.stopFor", { name: teacher.displayName })}>
                            {t("ai.stop")}
                          </Button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {editing !== null && (
        <PlanDialog
          plan={editing === "new" ? null : editing}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setToast(t("ai.planSaved"));
            setEditing(null);
            reload();
          }}
        />
      )}
      {activating !== null && (
        <ActivateDialog
          teacher={activating}
          plans={activePlans}
          onClose={() => setActivating(null)}
          onDone={() => {
            setToast(t("ai.activated", { name: activating.displayName }));
            setActivating(null);
            reload();
          }}
        />
      )}
      {stopping !== null && (
        <ConfirmDialog
          title={t("ai.stopTitle")}
          body={t("wa.stopBody", { name: stopping.displayName })}
          confirmLabel={t("ai.stop")}
          danger
          busy={busy}
          onConfirm={stop}
          onCancel={() => setStopping(null)}
        />
      )}
      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

function PlanDialog({ plan, onClose, onSaved }: { plan: MessagePlan | null; onClose: () => void; onSaved: () => void }) {
  const { t, errorMessage } = useI18n();
  const [name, setName] = useState(plan?.name ?? "");
  const [price, setPrice] = useState(plan ? String(plan.price) : "");
  const [messages, setMessages] = useState(plan ? String(plan.messagesPerMonth) : "");
  const [isActive, setIsActive] = useState(plan?.isActive ?? true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const ready = name.trim().length >= 2 && [price, messages].every((value) => value.trim() !== "" && Number(value) >= 0);

  async function save(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    const input = { name: name.trim(), price: Number(price), messagesPerMonth: Number(messages), isActive };
    try {
      if (plan) await api.updateMessagePlan(plan.id, input);
      else await api.createMessagePlan(input);
      onSaved();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={plan ? t("ai.editPlan", { name: plan.name }) : t("ai.newPlan")} onClose={onClose}>
      <form onSubmit={save} noValidate className="question-form">
        {error && <Alert>{error}</Alert>}
        <Field label={t("ai.planName")} value={name} onChange={(event) => setName(event.target.value)} maxLength={80} placeholder={t("ai.planExample")} />
        <div className="form-row">
          <Field label={t("ai.priceLabel")} type="number" inputMode="decimal" min={0} value={price} onChange={(event) => setPrice(event.target.value)} />
          <Field label={t("wa.messagesPerMonth")} type="number" inputMode="numeric" min={0} value={messages} onChange={(event) => setMessages(event.target.value)} />
        </div>
        <p className="field-hint">{t("ai.planHint")}</p>
        {plan && <CheckboxField label={t("ai.planVisible")} checked={isActive} onChange={setIsActive} />}
        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={!ready}>
            {t("common.save")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

function ActivateDialog({ teacher, plans, onClose, onDone }: { teacher: MessageTeacher; plans: MessagePlan[]; onClose: () => void; onDone: () => void }) {
  const { t, errorMessage } = useI18n();
  const [planId, setPlanId] = useState(plans[0]?.id ?? 0);
  const [note, setNote] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function save(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api.activateMessagePlan(teacher.tenantId, planId, note.trim() || null);
      onDone();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t("ai.activateFor", { name: teacher.displayName })} onClose={onClose}>
      <form onSubmit={save} noValidate className="question-form">
        {error && <Alert>{error}</Alert>}
        <SelectField label={t("ai.plan")} value={planId} onChange={(event) => setPlanId(Number(event.target.value))}>
          {plans.map((plan) => (
            <option key={plan.id} value={plan.id}>
              {plan.name} — {t("wa.planSummary", { messages: String(plan.messagesPerMonth) })}
            </option>
          ))}
        </SelectField>
        <Field label={t("ai.note")} value={note} onChange={(event) => setNote(event.target.value)} maxLength={200} placeholder={t("ai.noteExample")} />
        <p className="field-hint">{teacher.current ? t("ai.replaceHint") : t("ai.activateHint")}</p>
        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={planId === 0}>
            {t("ai.activate")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
