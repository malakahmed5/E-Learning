import { useCallback, useEffect, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import type { Assistant, Tenant } from "../../api/types";
import { AppLayout, PageHeader } from "../../components/layouts";
import { CredentialsDialog, useLoad } from "../../components/shared";
import { NewPasswordForm, StaffFields, checkStaffFields, emptyStaffFields, toNewStaffInput, type StaffFieldsValue } from "../../components/staffForms";
import { Alert, Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import { isValidSlug } from "../../validation";
import { adminNavItems } from "./adminNav";

// Login details to show once after creating someone or setting a new password.
type Credentials = { title: string; username: string | null; password: string };

// The owner: the list of teachers, registering a teacher (with username and first password),
// turning platforms on or off, giving a new password, and each teacher's assistants.
export function TeachersPage() {
  const { t, errorMessage, formatDate } = useI18n();

  const [tenants, setTenants] = useState<Tenant[] | null>(null);
  const [loadError, setLoadError] = useState<unknown>(null);
  const [showCreate, setShowCreate] = useState(false);
  const [turningOff, setTurningOff] = useState<Tenant | null>(null);
  const [passwordFor, setPasswordFor] = useState<Tenant | null>(null);
  const [assistantsOf, setAssistantsOf] = useState<Tenant | null>(null);
  const [domainFor, setDomainFor] = useState<Tenant | null>(null);
  const [actionBusy, setActionBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [credentials, setCredentials] = useState<Credentials | null>(null);
  const [toast, setToast] = useState<string | null>(null);

  const load = useCallback(() => {
    setLoadError(null);
    api.listTenants().then(setTenants).catch(setLoadError);
  }, []);

  useEffect(load, [load]);

  const clearToast = useCallback(() => setToast(null), []);

  async function changeStatus(tenant: Tenant, isActive: boolean) {
    setActionBusy(true);
    setActionError(null);
    try {
      await api.setTenantStatus(tenant.id, isActive);
      setToast(t("teachers.statusChanged"));
      load();
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setTurningOff(null);
      setActionBusy(false);
    }
  }

  async function setTeacherPassword(tenant: Tenant, password: string) {
    setActionBusy(true);
    setActionError(null);
    try {
      await api.resetTeacherPassword(tenant.id, password);
      setPasswordFor(null);
      setCredentials({ title: t("staff.newPasswordTitle"), username: tenant.teacherUsername, password });
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setActionBusy(false);
    }
  }

  return (
    <AppLayout navItems={adminNavItems}>
      <PageHeader
        title={t("teachers.title")}
        subtitle={t("teachers.subtitle")}
        action={<Button onClick={() => setShowCreate(true)}>{t("teachers.add")}</Button>}
      />

      {actionError && <Alert>{actionError}</Alert>}

      <section className="card">
        {loadError !== null && <ErrorState message={errorMessage(loadError)} onRetry={load} />}
        {loadError === null && tenants === null && <SkeletonRows />}
        {tenants !== null && tenants.length === 0 && (
          <EmptyState message={t("teachers.empty")} action={<Button onClick={() => setShowCreate(true)}>{t("teachers.add")}</Button>} />
        )}
        {tenants !== null && tenants.length > 0 && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("teachers.name")}</th>
                  <th scope="col">{t("teachers.link")}</th>
                  <th scope="col">{t("teachers.teacher")}</th>
                  <th scope="col">{t("teachers.phone")}</th>
                  <th scope="col">{t("teachers.status")}</th>
                  <th scope="col">{t("common.actions")}</th>
                </tr>
              </thead>
              <tbody>
                {tenants.map((tenant) => (
                  <tr key={tenant.id}>
                    <td>
                      <strong>{tenant.displayName}</strong>
                      <div className="muted small">{formatDate(tenant.createdAt)}</div>
                    </td>
                    <td dir="ltr">
                      <code>{tenant.slug}</code>
                      {tenant.customDomain && <div className="muted small">{tenant.customDomain}</div>}
                    </td>
                    <td>
                      {tenant.teacherFullName ?? "—"}
                      <div className="muted small" dir="ltr">
                        {tenant.teacherUsername ?? "—"}
                      </div>
                    </td>
                    <td dir="ltr">
                      {tenant.teacherPhoneNumber ?? "—"}
                      <div className="muted small">{tenant.teacherEmail ?? "—"}</div>
                    </td>
                    <td>
                      <span className={tenant.isActive ? "badge badge-success" : "badge badge-muted"}>
                        {tenant.isActive ? t("common.active") : t("common.inactive")}
                      </span>
                    </td>
                    <td>
                      <div className="row-actions">
                        {tenant.isActive ? (
                          <Button variant="ghost" onClick={() => setTurningOff(tenant)}>
                            {t("teachers.turnOff")}
                          </Button>
                        ) : (
                          <Button variant="ghost" busy={actionBusy} onClick={() => changeStatus(tenant, true)}>
                            {t("teachers.turnOn")}
                          </Button>
                        )}
                        <Button variant="ghost" onClick={() => setAssistantsOf(tenant)}>
                          {t("teachers.assistants")}
                        </Button>
                        <Button variant="ghost" onClick={() => setPasswordFor(tenant)}>
                          {t("staff.newPassword")}
                        </Button>
                        <Button variant="ghost" onClick={() => setDomainFor(tenant)}>
                          {t("domain.button")}
                        </Button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {showCreate && (
        <CreateTeacherDialog
          onClose={() => setShowCreate(false)}
          onCreated={(created) => {
            setShowCreate(false);
            setToast(t("teachers.created"));
            setCredentials(created);
            load();
          }}
        />
      )}

      {turningOff !== null && (
        <ConfirmDialog
          title={t("teachers.confirmOffTitle")}
          body={t("teachers.confirmOffBody", { name: turningOff.displayName })}
          confirmLabel={t("teachers.turnOff")}
          danger
          busy={actionBusy}
          onConfirm={() => changeStatus(turningOff, false)}
          onCancel={() => setTurningOff(null)}
        />
      )}

      {passwordFor !== null && (
        <Dialog title={t("staff.newPasswordFor", { name: passwordFor.teacherFullName ?? passwordFor.displayName })} onClose={() => setPasswordFor(null)}>
          <NewPasswordForm
            busy={actionBusy}
            error={actionError}
            onSubmit={(password) => setTeacherPassword(passwordFor, password)}
            onCancel={() => setPasswordFor(null)}
          />
        </Dialog>
      )}

      {domainFor !== null && (
        <DomainDialog
          tenant={domainFor}
          onClose={() => setDomainFor(null)}
          onSaved={() => {
            setDomainFor(null);
            setToast(t("domain.saved"));
            load();
          }}
        />
      )}

      {assistantsOf !== null && (
        <TeacherAssistantsDialog tenant={assistantsOf} onClose={() => setAssistantsOf(null)} onCredentials={setCredentials} />
      )}

      {credentials !== null && (
        <CredentialsDialog title={credentials.title} username={credentials.username} password={credentials.password} onClose={() => setCredentials(null)} />
      )}

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

// The form to register a teacher: the platform, then the teacher's login.
function CreateTeacherDialog({ onClose, onCreated }: { onClose: () => void; onCreated: (credentials: Credentials | null) => void }) {
  const { t, errorMessage } = useI18n();

  const [displayName, setDisplayName] = useState("");
  const [slug, setSlug] = useState("");
  const [teacher, setTeacher] = useState<StaffFieldsValue>(emptyStaffFields);
  const [slugError, setSlugError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<ReturnType<typeof checkStaffFields>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [existingNotice, setExistingNotice] = useState(false);
  const [busy, setBusy] = useState(false);

  // The username starts as the link name, which is usually what the owner wants.
  function changeSlug(value: string) {
    const next = value.toLowerCase();
    if (teacher.username === "" || teacher.username === slug) {
      setTeacher({ ...teacher, username: next });
    }
    setSlug(next);
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);

    const slugIsValid = isValidSlug(slug);
    const errors = checkStaffFields(teacher, t);
    setSlugError(slugIsValid ? null : t("validation.slug"));
    setFieldErrors(errors);
    if (!slugIsValid || Object.keys(errors).length > 0) {
      return;
    }

    setBusy(true);
    try {
      const input = toNewStaffInput(teacher);
      const response = await api.createTenant({
        slug,
        displayName: displayName.trim(),
        teacherFullName: input.fullName,
        teacherPhoneNumber: input.phoneNumber,
        teacherEmail: input.email,
        teacherUsername: input.username,
        teacherPassword: input.password,
      });
      if (response.existingAccount) {
        // The teacher already had a login (another subject): nothing new to hand over.
        setExistingNotice(true);
        return;
      }
      onCreated({ title: t("teachers.createdTitle"), username: input.username, password: input.password });
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  if (existingNotice) {
    return (
      <Dialog title={t("teachers.createdTitle")} onClose={() => onCreated(null)} footer={<Button onClick={() => onCreated(null)}>{t("common.close")}</Button>}>
        <p>{t("teachers.noInviteNeeded")}</p>
      </Dialog>
    );
  }

  const canSubmit = displayName.trim().length >= 2 && teacher.fullName.trim().length >= 2 && slug && teacher.phoneNumber && teacher.email && teacher.username;

  return (
    <Dialog title={t("teachers.add")} onClose={onClose}>
      <form onSubmit={handleSubmit} noValidate>
        {formError && <Alert>{formError}</Alert>}

        <Field label={t("teachers.form.displayName")} value={displayName} onChange={(event) => setDisplayName(event.target.value)} maxLength={150} autoFocus required />
        <Field
          label={t("teachers.form.slug")}
          hint={t("teachers.form.slugHint")}
          dir="ltr"
          value={slug}
          onChange={(event) => changeSlug(event.target.value)}
          error={slugError}
          maxLength={50}
          required
        />
        <StaffFields value={teacher} errors={fieldErrors} onChange={setTeacher} nameLabel={t("teachers.form.teacherName")} />

        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={!canSubmit}>
            {t("common.save")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

// The owner manages one teacher's assistants: list, add, and give a new password.
function TeacherAssistantsDialog({ tenant, onClose, onCredentials }: {
  tenant: Tenant;
  onClose: () => void;
  onCredentials: (credentials: Credentials) => void;
}) {
  const { t, errorMessage } = useI18n();
  const loadAssistants = useCallback(() => api.listTenantAssistants(tenant.id), [tenant.id]);
  const assistants = useLoad<Assistant[]>(loadAssistants);

  const [adding, setAdding] = useState(false);
  const [form, setForm] = useState<StaffFieldsValue>(emptyStaffFields);
  const [fieldErrors, setFieldErrors] = useState<ReturnType<typeof checkStaffFields>>({});
  const [passwordFor, setPasswordFor] = useState<Assistant | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function add(event: FormEvent) {
    event.preventDefault();
    setError(null);
    const errors = checkStaffFields(form, t);
    setFieldErrors(errors);
    if (Object.keys(errors).length > 0) {
      return;
    }

    setBusy(true);
    try {
      const input = toNewStaffInput(form);
      const response = await api.createTenantAssistant(tenant.id, input);
      assistants.reload();
      setAdding(false);
      setForm(emptyStaffFields());
      if (!response.existingAccount) {
        onCredentials({ title: t("assistants.createdTitle"), username: input.username, password: input.password });
      }
    } catch (addError) {
      setError(errorMessage(addError));
    } finally {
      setBusy(false);
    }
  }

  async function setPassword(assistant: Assistant, password: string) {
    setBusy(true);
    setError(null);
    try {
      await api.resetTenantAssistantPassword(tenant.id, assistant.id, password);
      setPasswordFor(null);
      onCredentials({ title: t("staff.newPasswordTitle"), username: assistant.username, password });
    } catch (resetError) {
      setError(errorMessage(resetError));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t("teachers.assistantsOf", { name: tenant.displayName })} onClose={onClose} footer={<Button onClick={onClose}>{t("common.close")}</Button>}>
      {error && <Alert>{error}</Alert>}

      {passwordFor !== null ? (
        <>
          <h3>{t("staff.newPasswordFor", { name: passwordFor.fullName })}</h3>
          <NewPasswordForm busy={busy} error={null} onSubmit={(password) => setPassword(passwordFor, password)} onCancel={() => setPasswordFor(null)} />
        </>
      ) : adding ? (
        <form onSubmit={add} noValidate>
          <StaffFields value={form} errors={fieldErrors} onChange={setForm} nameLabel={t("assistants.name")} />
          <div className="dialog-footer">
            <Button type="button" variant="ghost" onClick={() => setAdding(false)} disabled={busy}>
              {t("common.cancel")}
            </Button>
            <Button type="submit" busy={busy} disabled={form.fullName.trim().length < 2}>
              {t("common.save")}
            </Button>
          </div>
        </form>
      ) : (
        <>
          {assistants.data === null && assistants.error === null && <SkeletonRows rows={2} />}
          {assistants.error !== null && <ErrorState message={errorMessage(assistants.error)} onRetry={assistants.reload} />}
          {assistants.data !== null && assistants.data.length === 0 && <p className="muted">{t("assistants.empty")}</p>}
          {assistants.data !== null && assistants.data.length > 0 && (
            <ul className="column-list">
              {assistants.data.map((assistant) => (
                <li key={assistant.id}>
                  <span>
                    <strong>{assistant.fullName}</strong>
                    <span className="muted small" dir="ltr">
                      {" · "}
                      {assistant.username ?? "—"}
                      {" · "}
                      {assistant.phoneNumber}
                    </span>
                    {!assistant.isActive && <span className="badge badge-muted">{t("common.suspended")}</span>}
                  </span>
                  <Button variant="ghost" onClick={() => setPasswordFor(assistant)} aria-label={`${t("staff.newPassword")} ${assistant.fullName}`}>
                    {t("staff.newPassword")}
                  </Button>
                </li>
              ))}
            </ul>
          )}
          <Button onClick={() => setAdding(true)}>{t("assistants.add")}</Button>
        </>
      )}
    </Dialog>
  );
}

// The owner sets the teacher's own domain (for example mr-ahmed.com). The domain's DNS must point at the platform.
function DomainDialog({ tenant, onClose, onSaved }: { tenant: Tenant; onClose: () => void; onSaved: () => void }) {
  const { t, errorMessage } = useI18n();
  const [domain, setDomain] = useState(tenant.customDomain ?? "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function save(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api.setTeacherDomain(tenant.id, domain.trim() || null);
      onSaved();
    } catch (saveError) {
      setError(errorMessage(saveError));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t("domain.title", { name: tenant.displayName })} onClose={onClose}>
      <form onSubmit={save} noValidate>
        {error && <Alert>{error}</Alert>}
        <Field label={t("domain.label")} hint={t("domain.hint")} dir="ltr" placeholder="mr-ahmed.com" value={domain} onChange={(event) => setDomain(event.target.value)} maxLength={253} />
        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy}>
            {t("common.save")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
