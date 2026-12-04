import { useCallback, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { Chapter, Group, Homework, Question } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { MathText } from "../../components/MathText";
import { SelectField, useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { teacherNavItems } from "./teacherNav";

// Egypt's date today as "yyyy-mm-dd" (lessons are on Egypt's calendar).
function egyptToday(): string {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Africa/Cairo" }).format(new Date());
}

// Module 5, phase 2: homework per lesson. Make it from the bank, then follow each group's hand-ins.
export function HomeworkPage() {
  const { t, errorMessage, formatDate, formatDateTime } = useI18n();
  const { session } = useAuth();
  const [groupId, setGroupId] = useState<number | null>(null);
  const [creating, setCreating] = useState(false);
  const [deleting, setDeleting] = useState<Homework | null>(null);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  const groups = useLoad(useCallback(() => api.listGroups(false), []));
  const loadHomework = useCallback(() => api.listHomework(groupId), [groupId]);
  const homework = useLoad(loadHomework);

  if (!session?.activeMembership) {
    return null;
  }

  async function confirmDelete() {
    if (!deleting) return;
    setBusy(true);
    setActionError(null);
    try {
      await api.deleteHomework(deleting.id);
      setToast(t("homework.deleted"));
      homework.reload();
    } catch (error) {
      setActionError(errorMessage(error));
    } finally {
      setBusy(false);
      setDeleting(null);
    }
  }

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader
        title={t("homework.title")}
        subtitle={t("homework.subtitle")}
        action={
          <Button onClick={() => setCreating(true)} disabled={!groups.data?.length}>
            {t("homework.new")}
          </Button>
        }
      />

      <div className="toolbar">
        <select className="input" aria-label={t("homework.filterGroup")} value={groupId ?? ""} onChange={(event) => setGroupId(event.target.value === "" ? null : Number(event.target.value))}>
          <option value="">{t("homework.allGroups")}</option>
          {(groups.data ?? []).map((group) => (
            <option key={group.id} value={group.id}>
              {group.name}
            </option>
          ))}
        </select>
      </div>

      {actionError && <Alert>{actionError}</Alert>}
      {homework.error !== null && <ErrorState message={errorMessage(homework.error)} onRetry={homework.reload} />}
      {homework.error === null && homework.data === null && <SkeletonRows />}
      {homework.data !== null && homework.data.length === 0 && <EmptyState message={t("homework.empty")} />}
      {homework.data !== null && homework.data.length > 0 && (
        <ul className="homework-list">
          {homework.data.map((item) => (
            <li key={item.id} className="card homework-card">
              <div className="section-head">
                <h2>{item.title}</h2>
                <Button variant="ghost" onClick={() => setDeleting(item)}>
                  {t("common.delete")}
                </Button>
              </div>
              <p className="muted small">
                {t(`grade.${item.gradeLevel}` as TranslationKey)} · {t("homework.questionCount", { count: String(item.questionCount) })} ·{" "}
                {t("homework.maxScore", { score: String(item.maxScore) })}
                {item.quizQuestionCount > 0 && (
                  <>
                    {" "}
                    · {t("homework.quizSummary", { count: String(item.quizQuestionCount), pass: String(item.quizPassPercent), tries: String(item.quizMaxAttempts) })}
                  </>
                )}
              </p>
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr>
                      <th scope="col">{t("homework.group")}</th>
                      <th scope="col">{t("homework.lesson")}</th>
                      <th scope="col">{t("homework.closes")}</th>
                      <th scope="col">{t("homework.handedIn")}</th>
                      <th scope="col">{t("homework.waiting")}</th>
                      <th scope="col">{t("common.actions")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {item.targets.map((target) => (
                      <tr key={target.targetId}>
                        <td>{target.groupName}</td>
                        <td>{formatDate(target.lessonDate)}</td>
                        <td>{formatDateTime(target.closesAt)}</td>
                        <td>
                          {target.submitted} / {target.students}
                        </td>
                        <td>{target.waiting > 0 ? <span className="badge badge-warning">{target.waiting}</span> : "—"}</td>
                        <td>
                          <Link className="link-button" to={`/homework/targets/${target.targetId}`}>
                            {t("homework.openHandIns")}
                          </Link>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </li>
          ))}
        </ul>
      )}

      {creating && groups.data && (
        <NewHomeworkDialog
          groups={groups.data}
          onClose={() => setCreating(false)}
          onCreated={() => {
            setCreating(false);
            setToast(t("homework.created"));
            homework.reload();
          }}
        />
      )}

      {deleting !== null && (
        <ConfirmDialog
          title={t("homework.deleteTitle")}
          body={t("homework.deleteBody", { title: deleting.title })}
          confirmLabel={t("common.delete")}
          danger
          busy={busy}
          onConfirm={confirmDelete}
          onCancel={() => setDeleting(null)}
        />
      )}

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

// ---------- New homework ----------

function NewHomeworkDialog({ groups, onClose, onCreated }: { groups: Group[]; onClose: () => void; onCreated: () => void }) {
  const { t, errorMessage } = useI18n();
  const [title, setTitle] = useState("");
  const [lessonDate, setLessonDate] = useState(egyptToday());
  const [closeHours, setCloseHours] = useState("2");
  const [quizCount, setQuizCount] = useState("0");
  const [quizPass, setQuizPass] = useState("50");
  const [quizTries, setQuizTries] = useState("3");
  const [groupIds, setGroupIds] = useState<number[]>([]);
  const [questionIds, setQuestionIds] = useState<number[]>([]);
  const [chapterId, setChapterId] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // All the groups must be of one school year: the first chosen group decides it.
  const gradeLevel = groupIds.length > 0 ? groups.find((group) => group.id === groupIds[0])?.gradeLevel ?? null : null;

  const loadChapters = useCallback(() => (gradeLevel === null ? Promise.resolve<Chapter[]>([]) : api.listChapters(gradeLevel)), [gradeLevel]);
  const chapters = useLoad(loadChapters);
  const loadQuestions = useCallback(
    () =>
      gradeLevel === null
        ? Promise.resolve(null)
        : api.listQuestions({ gradeLevel, chapterId, topicId: null, type: null, difficulty: null, search: "", includeArchived: false, pageIndex: 1, pageSize: 100 }),
    [gradeLevel, chapterId],
  );
  const questions = useLoad(loadQuestions);

  function toggleGroup(group: Group) {
    setGroupIds((current) => {
      if (current.includes(group.id)) return current.filter((id) => id !== group.id);
      // A group of another year starts a new choice (and the picked questions no longer fit).
      if (gradeLevel !== null && group.gradeLevel !== gradeLevel) {
        setQuestionIds([]);
        setChapterId(null);
        return [group.id];
      }
      return [...current, group.id];
    });
  }

  function toggleQuestion(question: Question) {
    setQuestionIds((current) => (current.includes(question.id) ? current.filter((id) => id !== question.id) : [...current, question.id]));
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api.createHomework({
        title: title.trim(),
        lessonDate,
        groupIds,
        closeHoursBefore: Number(closeHours) || 0,
        questionIds,
        quizQuestionCount: Number(quizCount) || 0,
        quizPassPercent: Number(quizPass) || 0,
        quizMaxAttempts: Number(quizTries) || 1,
      });
      onCreated();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t("homework.new")} onClose={onClose}>
      <form onSubmit={save} noValidate className="question-form">
        {error && <Alert>{error}</Alert>}
        <Field label={t("homework.titleLabel")} value={title} onChange={(event) => setTitle(event.target.value)} maxLength={150} placeholder={t("homework.titleExample")} required />
        <div className="form-row">
          <Field label={t("homework.lessonDate")} type="date" value={lessonDate} onChange={(event) => setLessonDate(event.target.value)} hint={t("homework.lessonDateHint")} />
          <Field label={t("homework.closeHours")} type="number" inputMode="numeric" min={0} max={72} value={closeHours} onChange={(event) => setCloseHours(event.target.value)} hint={t("homework.closeHoursHint")} />
        </div>

        <fieldset className="choices-editor">
          <legend>{t("homework.groups")}</legend>
          {groups.map((group) => (
            <label key={group.id} className="radio-row">
              <input type="checkbox" checked={groupIds.includes(group.id)} onChange={() => toggleGroup(group)} /> {group.name}{" "}
              <span className="muted small">({t(`grade.${group.gradeLevel}` as TranslationKey)})</span>
            </label>
          ))}
        </fieldset>

        <fieldset className="choices-editor">
          <legend>{t("homework.questions", { count: String(questionIds.length) })}</legend>
          {gradeLevel === null ? (
            <p className="muted small">{t("homework.pickGroupFirst")}</p>
          ) : (
            <>
              <SelectField label={t("bank.chapter")} value={chapterId ?? ""} onChange={(event) => setChapterId(event.target.value === "" ? null : Number(event.target.value))}>
                <option value="">{t("bank.allChapters")}</option>
                {(chapters.data ?? []).map((chapter) => (
                  <option key={chapter.id} value={chapter.id}>
                    {chapter.name}
                  </option>
                ))}
              </SelectField>
              {questions.data === null && <SkeletonRows rows={2} />}
              {questions.data !== null && questions.data.count === 0 && <p className="muted small">{t("homework.noQuestions")}</p>}
              <ul className="pick-list">
                {(questions.data?.data ?? []).map((question) => (
                  <li key={question.id}>
                    <label className="pick-row">
                      <input type="checkbox" checked={questionIds.includes(question.id)} onChange={() => toggleQuestion(question)} aria-label={t("homework.pickQuestion", { id: String(question.id) })} />
                      <span>
                        <MathText text={question.text} />
                        <span className="muted small">
                          {" "}
                          · {t(`bank.type.${question.type}` as TranslationKey)} · {t(`bank.difficulty.${question.difficulty}` as TranslationKey)} ·{" "}
                          {t("bank.points", { count: String(question.points) })}
                        </span>
                      </span>
                    </label>
                  </li>
                ))}
              </ul>
            </>
          )}
        </fieldset>

        <fieldset className="choices-editor">
          <legend>{t("homework.quiz")}</legend>
          <p className="field-hint">{t("homework.quizHelp")}</p>
          <div className="form-row">
            <Field label={t("homework.quizCount")} type="number" inputMode="numeric" min={0} max={30} value={quizCount} onChange={(event) => setQuizCount(event.target.value)} hint={t("homework.quizCountHint")} />
            <Field label={t("homework.quizPass")} type="number" inputMode="numeric" min={0} max={100} value={quizPass} onChange={(event) => setQuizPass(event.target.value)} disabled={Number(quizCount) === 0} />
            <Field label={t("homework.quizTries")} type="number" inputMode="numeric" min={1} max={10} value={quizTries} onChange={(event) => setQuizTries(event.target.value)} disabled={Number(quizCount) === 0} />
          </div>
        </fieldset>

        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={title.trim().length < 2 || groupIds.length === 0 || questionIds.length === 0}>
            {t("homework.create")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
