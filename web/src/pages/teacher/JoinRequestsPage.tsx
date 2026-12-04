import { useCallback, useState } from "react";
import * as api from "../../api/endpoints";
import type { Group, JoinRequest } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, EmptyState, ErrorState, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { teacherNavItems } from "./teacherNav";

// Students who signed up on the teacher's link (decision D2.3). Approve into a group, or reject.
export function JoinRequestsPage() {
  const { t, errorMessage, formatDate } = useI18n();
  const { session } = useAuth();
  const requests = useLoad<JoinRequest[]>(api.listJoinRequests);
  const loadGroups = useCallback(() => api.listGroups(false), []);
  const groups = useLoad<Group[]>(loadGroups);
  const [chosenGroup, setChosenGroup] = useState<Record<number, number>>({});
  const [rejecting, setRejecting] = useState<JoinRequest | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  if (!session?.activeMembership) {
    return null;
  }

  async function run(action: () => Promise<unknown>, message: string) {
    setBusy(true);
    setError(null);
    try {
      await action();
      setToast(message);
      requests.reload();
    } catch (runError) {
      setError(errorMessage(runError));
    } finally {
      setBusy(false);
      setRejecting(null);
    }
  }

  const groupFor = (request: JoinRequest, options: Group[]) =>
    chosenGroup[request.id] ?? request.preferredGroupId ?? options[0]?.id ?? 0;

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader title={t("joinRequests.title")} subtitle={t("joinRequests.subtitle", { link: `${window.location.origin}/t/${session.activeMembership.tenantSlug}` })} />
      {error && <Alert>{error}</Alert>}

      <section className="card">
        {requests.error !== null && <ErrorState message={errorMessage(requests.error)} onRetry={requests.reload} />}
        {requests.error === null && requests.data === null && <SkeletonRows />}
        {requests.data !== null && requests.data.length === 0 && <EmptyState message={t("joinRequests.empty")} />}
        {requests.data !== null && requests.data.length > 0 && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th scope="col">{t("students.name")}</th>
                  <th scope="col">{t("students.parent")}</th>
                  <th scope="col">{t("students.group")}</th>
                  <th scope="col">{t("common.actions")}</th>
                </tr>
              </thead>
              <tbody>
                {requests.data.map((request) => {
                  const options = (groups.data ?? []).filter((group) => group.gradeLevel === request.gradeLevel);
                  return (
                    <tr key={request.id}>
                      <td>
                        <strong>{request.fullName}</strong>
                        <div className="muted small" dir="ltr">
                          {request.phoneNumber} · {request.email}
                        </div>
                        <div className="muted small">
                          {t(`grade.${request.gradeLevel}` as TranslationKey)} · {formatDate(request.createdAt)}
                        </div>
                      </td>
                      <td>
                        {request.parentName}
                        <div className="muted small" dir="ltr">
                          {request.parentWhatsApp}
                        </div>
                      </td>
                      <td>
                        <select
                          className="input"
                          aria-label={t("joinRequests.groupFor", { name: request.fullName })}
                          value={groupFor(request, options)}
                          onChange={(event) => setChosenGroup((current) => ({ ...current, [request.id]: Number(event.target.value) }))}
                        >
                          {options.map((group) => (
                            <option key={group.id} value={group.id}>
                              {group.name}
                            </option>
                          ))}
                        </select>
                        {options.length === 0 && <div className="small text-warning">{t("joinRequests.noGroup")}</div>}
                      </td>
                      <td>
                        <div className="row-actions">
                          <Button
                            disabled={busy || options.length === 0}
                            onClick={() => run(() => api.approveJoinRequest(request.id, groupFor(request, options)), t("joinRequests.approved", { name: request.fullName }))}
                            aria-label={`${t("joinRequests.approve")} ${request.fullName}`}
                          >
                            {t("joinRequests.approve")}
                          </Button>
                          <Button variant="ghost" disabled={busy} onClick={() => setRejecting(request)} aria-label={`${t("joinRequests.reject")} ${request.fullName}`}>
                            {t("joinRequests.reject")}
                          </Button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {rejecting !== null && (
        <ConfirmDialog
          title={t("joinRequests.rejectTitle")}
          body={t("joinRequests.rejectBody", { name: rejecting.fullName })}
          confirmLabel={t("joinRequests.reject")}
          danger
          busy={busy}
          onConfirm={() => run(() => api.rejectJoinRequest(rejecting.id), t("joinRequests.rejected"))}
          onCancel={() => setRejecting(null)}
        />
      )}

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}
