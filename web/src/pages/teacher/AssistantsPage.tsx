import { useCallback, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import { ALL_PERMISSIONS, type Assistant, type Permission } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { CredentialsDialog, useLoad } from "../../components/shared";
import { NewPasswordForm, StaffFields, checkStaffFields, emptyStaffFields, toNewStaffInput, type StaffFieldsValue } from "../../components/staffForms";
import { CheckboxField } from "../../components/shared";
import { Alert, Button, ConfirmDialog, Dialog, EmptyState, ErrorState, SkeletonRows, Toast } from "../../components/ui";
import type { TranslationKey } from "../../i18n/ar";
import { useI18n } from "../../i18n";
import { teacherNavItems } from "./teacherNav";

type Credentials = { title: string; username: string | null; password: string };

// Teacher only: add assistants (username + first password), suspend or restore them, and give a new password.
export function AssistantsPage() {
  const { t, errorMessage } = useI18n();
  const { session } = useAuth();

  const assistants = useLoad(api.listAssistants);
  const [showCreate, setShowCreate] = useState(false);
  const [suspending, setSuspending] = useState<Assistant | null>(null);
  const [passwordFor, setPasswordFor] = useState<Assistant | null>(null);
  const [permissionsFor, setPermissionsFor] = useState<Assistant | null>(null);
  const [credentials, setCredentials] = useState<Credentials | null>(null);
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  if (!session?.activeMembership) {
    return null;
  }

  async function changeStatus(assistant: Assistant, isActive: boolean) {
    setBusy(true);
    setActionError(null);
    try {
      await api.setAssistantActive(assistant.id, isActive);
      setToast(t("assistants.statusChanged"));
      assistants.reload();
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setSuspending(null);
      setBusy(false);
    }
  }

  async function setPassword(assistant: Assistant, password: string) {
    setBusy(true);
    setActionError(null);
    try {
      await api.resetAssistantPassword(assistant.id, password);
      setPasswordFor(null);
      setCredentials({ title: t("staff.newPasswordTitle"), username: assistant.username, password });
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader
        title={t("assistants.title")}
        subtitle={t("assistants.subtitle")}
        action={<Button onClick={() => setShowCreate(true)}>{t("assistants.add")}</Button>}
      />

      {actionError && <Alert>{actionError}</Alert>}

      <section className="card">
        {assistants.error !== null && <ErrorState message={errorMessage(assistants.error)} onRetry={assistants.reload} />}
        {assistants.error === null && assistants.data === null && <SkeletonRows />}
        {assistants.data !== null && assistants.data.length === 0 && <EmptyState message={t("assistants.empty")} />}
        {assistants.data !== null && assistants.data.length > 0 && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("assistants.name")}</th>
                  <th scope="col">{t("staff.username")}</th>
                  <th scope="col">{t("assistants.phone")}</th>
                  <th scope="col">{t("teachers.status")}</th>
                  <th scope="col">{t("common.actions")}</th>
                </tr>
              </thead>
              <tbody>
                {assistants.data.map((assistant) => (
                  <tr key={assistant.id}>
                    <td>
                      <strong>{assistant.fullName}</strong>
                    </td>
                    <td dir="ltr">{assistant.username ?? "—"}</td>
                    <td dir="ltr">
                      {assistant.phoneNumber}
                      <div className="muted small">{assistant.email ?? "—"}</div>
                    </td>
                    <td>
                      <span className={assistant.isActive ? "badge badge-success" : "badge badge-muted"}>
                        {assistant.isActive ? t("common.active") : t("common.suspended")}
                      </span>
                    </td>
                    <td>
                      <div className="row-actions">
                        {assistant.isActive ? (
                          <Button variant="ghost" onClick={() => setSuspending(assistant)}>
                            {t("common.suspend")}
                          </Button>
                        ) : (
                          <Button variant="ghost" disabled={busy} onClick={() => changeStatus(assistant, true)}>
                            {t("common.restore")}
                          </Button>
                        )}
                        <Button variant="ghost" onClick={() => setPermissionsFor(assistant)}>
                          {t("permissions.button")}
                        </Button>
                        <Button variant="ghost" onClick={() => setPasswordFor(assistant)}>
                          {t("staff.newPassword")}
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
        <CreateAssistantDialog
          onClose={() => setShowCreate(false)}
          onCreated={(created) => {
            setShowCreate(false);
            setToast(t("assistants.created"));
            setCredentials(created);
            assistants.reload();
          }}
        />
      )}

      {suspending !== null && (
        <ConfirmDialog
          title={t("assistants.confirmSuspendTitle")}
          body={t("assistants.confirmSuspendBody", { name: suspending.fullName })}
          confirmLabel={t("common.suspend")}
          danger
          busy={busy}
          onConfirm={() => changeStatus(suspending, false)}
          onCancel={() => setSuspending(null)}
        />
      )}

      {passwordFor !== null && (
        <Dialog title={t("staff.newPasswordFor", { name: passwordFor.fullName })} onClose={() => setPasswordFor(null)}>
          <NewPasswordForm busy={busy} error={actionError} onSubmit={(password) => setPassword(passwordFor, password)} onCancel={() => setPasswordFor(null)} />
        </Dialog>
      )}

      {permissionsFor !== null && (
        <PermissionsDialog
          assistant={permissionsFor}
          onClose={() => setPermissionsFor(null)}
          onSaved={() => {
            setPermissionsFor(null);
            setToast(t("permissions.saved"));
            assistants.reload();
          }}
        />
      )}

      {credentials !== null && (
        <CredentialsDialog title={credentials.title} username={credentials.username} password={credentials.password} onClose={() => setCredentials(null)} />
      )}

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

function CreateAssistantDialog({ onClose, onCreated }: { onClose: () => void; onCreated: (credentials: Credentials | null) => void }) {
  const { t, errorMessage } = useI18n();

  const [form, setForm] = useState<StaffFieldsValue>(emptyStaffFields);
  const [fieldErrors, setFieldErrors] = useState<ReturnType<typeof checkStaffFields>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);
    const errors = checkStaffFields(form, t);
    setFieldErrors(errors);
    if (Object.keys(errors).length > 0) {
      return;
    }

    setBusy(true);
    try {
      const input = toNewStaffInput(form);
      const response = await api.createAssistant(input);
      // A person who already had a login (for example the assistant of another teacher) keeps it.
      onCreated(response.existingAccount ? null : { title: t("assistants.createdTitle"), username: input.username, password: input.password });
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t("assistants.add")} onClose={onClose}>
      <form onSubmit={handleSubmit} noValidate>
        {formError && <Alert>{formError}</Alert>}
        <StaffFields value={form} errors={fieldErrors} onChange={setForm} nameLabel={t("assistants.name")} />
        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={form.fullName.trim().length < 2 || !form.phoneNumber || !form.email || !form.username}>
            {t("common.save")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

// The teacher ticks what this assistant may do. It works on the assistant's next click.
function PermissionsDialog({ assistant, onClose, onSaved }: { assistant: Assistant; onClose: () => void; onSaved: () => void }) {
  const { t, errorMessage } = useI18n();
  const [chosen, setChosen] = useState<Permission[]>(assistant.permissions);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function toggle(permission: Permission, on: boolean) {
    setChosen((current) => (on ? [...current.filter((p) => p !== permission), permission] : current.filter((p) => p !== permission)));
  }

  async function save() {
    setBusy(true);
    setError(null);
    try {
      await api.setAssistantPermissions(assistant.id, chosen);
      onSaved();
    } catch (saveError) {
      setError(errorMessage(saveError));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog
      title={t("permissions.title", { name: assistant.fullName })}
      onClose={onClose}
      footer={
        <>
          <Button variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button onClick={save} busy={busy}>
            {t("common.save")}
          </Button>
        </>
      }
    >
      {error && <Alert>{error}</Alert>}
      <p className="muted small">{t("permissions.help")}</p>
      {ALL_PERMISSIONS.map((permission) => (
        <div key={permission}>
          <CheckboxField
            label={t(`permissions.${permission}` as TranslationKey)}
            checked={chosen.includes(permission)}
            onChange={(on) => toggle(permission, on)}
          />
          <p className="muted small permission-hint">{t(`permissions.${permission}.hint` as TranslationKey)}</p>
        </div>
      ))}
    </Dialog>
  );
}
