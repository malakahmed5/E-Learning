import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import * as api from "../api/endpoints";
import type { ChatThread } from "../api/types";
import { useAuth } from "../auth/AuthContext";
import { AppLayout, PageHeader } from "../components/layouts";
import { MathText } from "../components/MathText";
import { SelectField, useLoad } from "../components/shared";
import { Alert, Button, EmptyState, ErrorState, SkeletonRows } from "../components/ui";
import { useI18n } from "../i18n";
import { teacherNavItems } from "./teacher/teacherNav";

// Module 6 (docs/13: A11–A15): the chatbot. Students ask about a chapter (from the teacher's booklet) or about
// a mistake; the teacher has a helper. Each person sees only their own conversations.
export function ChatPage() {
  const { t, errorMessage, formatDateTime } = useI18n();
  const { session } = useAuth();
  const role = session?.activeMembership?.role;
  const isStudent = role === "Student";
  const [params, setParams] = useSearchParams();
  const threadId = params.get("thread") ? Number(params.get("thread")) : null;

  const home = useLoad(useCallback(() => (isStudent ? api.getMyChat() : api.getStaffChat()), [isStudent]));
  const [thread, setThread] = useState<ChatThread | null>(null);
  const [chapterId, setChapterId] = useState<number | "">("");
  const [text, setText] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const end = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    if (threadId === null) {
      setThread(null);
      return;
    }
    setError(null);
    let active = true;
    (isStudent ? api.getMyChatThread(threadId) : api.getStaffChatThread(threadId)).then((loaded) => active && setThread(loaded)).catch((problem) => active && setError(errorMessage(problem)));
    return () => {
      active = false;
    };
  }, [threadId, isStudent, errorMessage]);

  useEffect(() => {
    end.current?.scrollIntoView({ block: "end" });
  }, [thread?.messages.length]);

  if (!session?.activeMembership) {
    return null;
  }

  async function start() {
    setBusy(true);
    setError(null);
    try {
      const created = isStudent
        ? await api.startMyChat({ kind: "Lesson", chapterId: chapterId === "" ? null : chapterId })
        : await api.startStaffChat({ kind: "TeacherHelper", chapterId: chapterId === "" ? null : chapterId });
      setParams({ thread: String(created.id) });
      home.reload();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  async function send(event: FormEvent) {
    event.preventDefault();
    if (!thread || text.trim() === "") return;
    setBusy(true);
    setError(null);
    const sent = text.trim();
    // Show the question at once while the AI answers.
    setThread({ ...thread, messages: [...thread.messages, { fromUser: true, text: sent, at: new Date().toISOString() }] });
    setText("");
    try {
      const updated = isStudent ? await api.sendMyChat(thread.id, sent) : await api.sendStaffChat(thread.id, sent);
      setThread(updated);
      home.reload();
    } catch (problem) {
      setThread(thread);
      setText(sent);
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  const data = home.data;
  const left = data && isStudent ? Math.max(data.dailyLimit - data.usedToday, 0) : null;
  const navItems = isStudent ? [] : teacherNavItems(session.activeMembership.role, session.activeMembership.permissions);

  return (
    <AppLayout navItems={navItems}>
      <PageHeader title={isStudent ? t("chat.studentTitle") : t("chat.staffTitle")} subtitle={isStudent ? t("chat.studentSubtitle") : t("chat.staffSubtitle")} />
      {home.error !== null && <ErrorState message={errorMessage(home.error)} onRetry={home.reload} />}
      {home.error === null && data === null && <SkeletonRows />}

      {data && (
        <div className="chat-layout">
          <aside className="card chat-side" aria-label={t("chat.conversations")}>
            <h2>{t("chat.new")}</h2>
            {isStudent && data.chapters.length === 0 ? (
              <p className="muted small">{t("chat.noChapters")}</p>
            ) : (
              <>
                <SelectField label={t("bank.chapter")} value={chapterId} onChange={(event) => setChapterId(event.target.value === "" ? "" : Number(event.target.value))}>
                  <option value="">{isStudent ? t("chat.pickChapter") : t("chat.anyChapter")}</option>
                  {data.chapters.map((chapter) => (
                    <option key={chapter.chapterId} value={chapter.chapterId}>
                      {chapter.name}
                    </option>
                  ))}
                </SelectField>
                <Button onClick={start} busy={busy && !thread} disabled={isStudent && chapterId === ""}>
                  {t("chat.start")}
                </Button>
              </>
            )}
            {isStudent && <p className="field-hint">{t("chat.privacy")}</p>}

            <h2>{t("chat.conversations")}</h2>
            {data.threads.length === 0 ? (
              <p className="muted small">{t("chat.none")}</p>
            ) : (
              <ul className="chat-threads">
                {data.threads.map((item) => (
                  <li key={item.id}>
                    <button type="button" className={item.id === threadId ? "chat-thread is-open" : "chat-thread"} aria-current={item.id === threadId ? "true" : undefined} onClick={() => setParams({ thread: String(item.id) })}>
                      <span>{item.kind === "Mistake" ? "❓ " : "💬 "}{item.title}</span>
                      <span className="muted small">{formatDateTime(item.lastAt)}</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </aside>

          <section className="card chat-main" aria-label={thread?.title ?? t("chat.conversation")}>
            {error && <Alert>{error}</Alert>}
            {!thread ? (
              <EmptyState message={t("chat.pick")} />
            ) : (
              <>
                <h2>{thread.title}</h2>
                <div className="chat-messages" role="log" aria-live="polite">
                  {thread.messages.length === 0 && <p className="muted small">{thread.kind === "Mistake" ? t("chat.mistakeStart") : t("chat.emptyThread")}</p>}
                  {thread.messages.map((message, index) => (
                    <div key={index} className={message.fromUser ? "chat-bubble from-user" : "chat-bubble from-ai"}>
                      <span className="visually-hidden">{message.fromUser ? t("chat.you") : t("chat.ai")}: </span>
                      <MathText text={message.text} />
                    </div>
                  ))}
                  {busy && <div className="chat-bubble from-ai is-typing">{t("chat.thinking")}</div>}
                  <div ref={end} />
                </div>
                <form className="chat-form" onSubmit={send}>
                  <label htmlFor="chat-text" className="visually-hidden">
                    {t("chat.yourMessage")}
                  </label>
                  <textarea
                    id="chat-text"
                    className="input textarea"
                    rows={2}
                    maxLength={2000}
                    value={text}
                    placeholder={t("chat.placeholder")}
                    onChange={(event) => setText(event.target.value)}
                    onKeyDown={(event) => {
                      if (event.key === "Enter" && !event.shiftKey) {
                        event.preventDefault();
                        event.currentTarget.form?.requestSubmit();
                      }
                    }}
                  />
                  <Button type="submit" busy={busy} disabled={text.trim() === "" || left === 0}>
                    {t("chat.send")}
                  </Button>
                </form>
                {left !== null && <p className="muted small" role="status">{t("chat.left", { left: String(left), limit: String(data.dailyLimit) })}</p>}
              </>
            )}
          </section>
        </div>
      )}
    </AppLayout>
  );
}
