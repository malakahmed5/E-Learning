import { useCallback, useEffect, useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import * as api from "../api/endpoints";
import type { SupportThread, SupportTicket } from "../api/types";
import { useAuth } from "../auth/AuthContext";
import { AppLayout, PageHeader } from "../components/layouts";
import { Pagination, SelectField, useLoad } from "../components/shared";
import { SUPPORT_CHANGED } from "../components/supportUnread";
import { Alert, Button, EmptyState, ErrorState, Field, SkeletonRows } from "../components/ui";
import { useI18n } from "../i18n";
import type { TranslationKey } from "../i18n/ar";
import { adminNavItems } from "./admin/adminNav";
import { teacherNavItems } from "./teacher/teacherNav";

// Module 11 (docs/16: O3, O9-O12): problems. Students and teachers send them; the teacher side or the owner answers.
export function SupportPage({ asOwner = false }: { asOwner?: boolean }) {
  const { t, errorMessage, formatDateTime } = useI18n();
  const { session } = useAuth();
  const membership = session?.activeMembership;
  const role = asOwner ? "Owner" : membership?.role;
  const hasInbox = role === "Owner" || role === "Teacher" || role === "Assistant";
  const canAsk = role === "Student" || role === "Teacher";

  const [params, setParams] = useSearchParams();
  const ticketId = params.get("ticket") ? Number(params.get("ticket")) : null;
  const [closed, setClosed] = useState("false");
  const [pageIndex, setPageIndex] = useState(1);
  const [asking, setAsking] = useState(false);

  const inbox = useLoad(
    useCallback(
      () => (hasInbox ? api.listSupportInbox(asOwner, closed === "" ? null : closed === "true", pageIndex) : Promise.resolve(null)),
      [hasInbox, asOwner, closed, pageIndex],
    ),
  );
  const mine = useLoad(useCallback(() => (canAsk ? api.listMySupport() : Promise.resolve([])), [canAsk]));

  const [thread, setThread] = useState<SupportThread | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);

  const reloadInbox = inbox.reload;
  const reloadMine = mine.reload;
  const refresh = useCallback(() => {
    reloadInbox();
    reloadMine();
    window.dispatchEvent(new Event(SUPPORT_CHANGED));
  }, [reloadInbox, reloadMine]);

  useEffect(() => {
    setThread(null);
    setError(null);
    setText("");
    if (ticketId === null) return;
    let active = true;
    api
      .getSupportTicket(asOwner, ticketId)
      .then((loaded) => {
        if (!active) return;
        setThread(loaded);
        refresh();
      })
      .catch((problem) => active && setError(errorMessage(problem)));
    return () => {
      active = false;
    };
  }, [ticketId, asOwner, errorMessage, refresh]);

  if (!session || !role) {
    return null;
  }

  function open(id: number) {
    setAsking(false);
    setParams({ ticket: String(id) });
  }

  async function send(event: FormEvent) {
    event.preventDefault();
    if (!thread || text.trim() === "") return;
    setBusy(true);
    setError(null);
    try {
      setThread(await api.sendSupportMessage(asOwner, thread.id, text.trim()));
      setText("");
      refresh();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  async function close() {
    if (!thread) return;
    setBusy(true);
    setError(null);
    try {
      await api.closeSupportTicket(asOwner, thread.id);
      setThread({ ...thread, isClosed: true });
      refresh();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  function list(tickets: SupportTicket[], received: boolean) {
    return (
      <ul className="chat-threads">
        {tickets.map((ticket) => (
          <li key={ticket.id}>
            <button type="button" className={ticket.id === ticketId ? "chat-thread is-open" : "chat-thread"} aria-current={ticket.id === ticketId ? "true" : undefined} onClick={() => open(ticket.id)}>
              <strong>{ticket.subject}</strong>
              <span className="muted small">
                {received
                  ? `${ticket.openedByName}${asOwner ? ` · ${t(`role.${ticket.openedByRole}` as TranslationKey)} · ${ticket.tenantName}` : ""}`
                  : t(`support.to.${ticket.target}` as TranslationKey)}
              </span>
              <span className="muted small">{formatDateTime(ticket.lastMessageAt)}</span>
              <span className="reason-badges">
                {ticket.unread && <span className="badge badge-warning">{t("support.unread")}</span>}
                <span className={ticket.isClosed ? "badge badge-muted" : "badge badge-success"}>{ticket.isClosed ? t("support.closed") : t("support.opened")}</span>
              </span>
            </button>
          </li>
        ))}
      </ul>
    );
  }

  const navItems = membership && !asOwner ? teacherNavItems(membership.role, membership.permissions) : adminNavItems;
  const subtitle = role === "Student" ? t("support.studentSubtitle") : role === "Teacher" ? t("support.teacherSubtitle") : t("support.answerSubtitle");

  return (
    <AppLayout navItems={navItems}>
      <PageHeader
        title={t("support.title")}
        subtitle={subtitle}
        action={
          canAsk ? (
            <Button
              onClick={() => {
                setAsking(true);
                setParams({});
              }}
            >
              {t("support.new")}
            </Button>
          ) : undefined
        }
      />
      <div className="chat-layout">
        <div className="chat-side">
          {hasInbox && (
            <section className="card" aria-labelledby="support-inbox-title">
              <h2 id="support-inbox-title">{asOwner ? t("support.ownerInbox") : t("support.staffInbox")}</h2>
              <SelectField
                label={t("support.show")}
                value={closed}
                onChange={(event) => {
                  setClosed(event.target.value);
                  setPageIndex(1);
                }}
              >
                <option value="false">{t("support.filterOpen")}</option>
                <option value="true">{t("support.filterClosed")}</option>
                <option value="">{t("support.filterAll")}</option>
              </SelectField>
              {inbox.error !== null && <ErrorState message={errorMessage(inbox.error)} onRetry={inbox.reload} />}
              {inbox.error === null && inbox.data === null && <SkeletonRows />}
              {inbox.data && (inbox.data.data.length === 0 ? <p className="muted small">{t("support.emptyInbox")}</p> : list(inbox.data.data, true))}
              {inbox.data && <Pagination pageIndex={pageIndex} pageSize={inbox.data.pageSize} totalCount={inbox.data.count} onChange={setPageIndex} />}
            </section>
          )}
          {canAsk && (
            <section className="card" aria-labelledby="support-mine-title">
              <h2 id="support-mine-title">{t("support.mine")}</h2>
              {mine.error !== null && <ErrorState message={errorMessage(mine.error)} onRetry={mine.reload} />}
              {mine.error === null && mine.data === null && <SkeletonRows />}
              {mine.data && (mine.data.length === 0 ? <p className="muted small">{t("support.emptyMine")}</p> : list(mine.data, false))}
            </section>
          )}
        </div>

        {asking ? (
          <AskForm
            isStudent={role === "Student"}
            onSent={(created) => {
              open(created.id);
              refresh();
            }}
            onCancel={() => setAsking(false)}
          />
        ) : (
          <section className="card chat-main" aria-label={thread?.subject ?? t("support.conversation")}>
            {error && <Alert>{error}</Alert>}
            {!thread && !error && (ticketId === null ? <EmptyState message={t("support.pick")} /> : <SkeletonRows />)}
            {thread && (
              <>
                <h2>{thread.subject}</h2>
                <p className="muted small">
                  {thread.isMine ? t(`support.to.${thread.target}` as TranslationKey) : `${thread.openedByName} · ${t(`role.${thread.openedByRole}` as TranslationKey)} · ${thread.tenantName}`}
                </p>
                <div className="chat-messages" role="log" aria-live="polite">
                  {thread.messages.map((message) => (
                    <div key={message.id} className={message.fromOpener === thread.isMine ? "chat-bubble from-user" : "chat-bubble from-ai"}>
                      <strong className="small">{message.authorName}</strong>
                      <div>{message.text}</div>
                      <span className="small">{formatDateTime(message.at)}</span>
                    </div>
                  ))}
                </div>
                {thread.isClosed && <Alert kind="info">{t("support.closedNote")}</Alert>}
                <form className="chat-form" onSubmit={send}>
                  <label htmlFor="support-text" className="visually-hidden">
                    {t("support.reply")}
                  </label>
                  <textarea id="support-text" className="input textarea" rows={3} maxLength={2000} value={text} placeholder={t("support.reply")} onChange={(event) => setText(event.target.value)} />
                  <Button type="submit" busy={busy} disabled={text.trim() === ""}>
                    {t("support.send")}
                  </Button>
                </form>
                {!thread.isMine && !thread.isClosed && (
                  <div>
                    <Button variant="secondary" disabled={busy} onClick={close}>
                      {t("support.close")}
                    </Button>
                  </div>
                )}
              </>
            )}
          </section>
        )}
      </div>
    </AppLayout>
  );
}

function AskForm({ isStudent, onSent, onCancel }: { isStudent: boolean; onSent: (created: SupportThread) => void; onCancel: () => void }) {
  const { t, errorMessage } = useI18n();
  const [target, setTarget] = useState<"" | "Teacher" | "Owner">(isStudent ? "" : "Owner");
  const [subject, setSubject] = useState("");
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const ready = target !== "" && subject.trim().length >= 3 && text.trim().length >= 3;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (target === "" || !ready) return;
    setBusy(true);
    setError(null);
    try {
      onSent(await api.openSupportTicket({ target, subject: subject.trim(), text: text.trim() }));
    } catch (problem) {
      setError(errorMessage(problem));
      setBusy(false);
    }
  }

  return (
    <section className="card" aria-labelledby="support-new-title">
      <h2 id="support-new-title">{t("support.new")}</h2>
      {error && <Alert>{error}</Alert>}
      <form onSubmit={submit}>
        {isStudent && (
          <SelectField label={t("support.about")} value={target} onChange={(event) => setTarget(event.target.value as "" | "Teacher" | "Owner")}>
            <option value="">{t("support.choose")}</option>
            <option value="Teacher">{t("support.aboutTeacher")}</option>
            <option value="Owner">{t("support.aboutOwner")}</option>
          </SelectField>
        )}
        <Field label={t("support.subject")} value={subject} maxLength={150} onChange={(event) => setSubject(event.target.value)} />
        <div className="field">
          <label htmlFor="support-details">{t("support.details")}</label>
          <textarea id="support-details" className="input textarea" rows={6} maxLength={2000} value={text} onChange={(event) => setText(event.target.value)} />
        </div>
        <div className="toolbar">
          <Button type="submit" busy={busy} disabled={!ready}>
            {t("support.sendProblem")}
          </Button>
          <Button type="button" variant="secondary" onClick={onCancel}>
            {t("common.cancel")}
          </Button>
        </div>
      </form>
    </section>
  );
}
