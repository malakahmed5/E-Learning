import { useCallback, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import * as api from "../../api/endpoints";
import { DIFFICULTIES, type AnswerSheetItem, type Chapter, type Difficulty, type Exam, type ExamRuleInput, type ExamTimingKind, type Group } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { MathText } from "../../components/MathText";
import { CheckboxField, SelectField, useLoad } from "../../components/shared";
import { Alert, Button, ConfirmDialog, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { AnswerSheetEditor, sheetItemReady } from "./answerSheetEditor";
import { teacherNavItems } from "./teacherNav";

// "2026-12-05T16:00" in the browser's time (Egypt for the teachers) → ISO time for the API.
function toIso(local: string): string {
  return new Date(local).toISOString();
}

function localInput(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

// Module 5, phase 3: online exams (E8, E10, E17).
export function ExamsPage() {
  const { t, errorMessage, formatDateTime } = useI18n();
  const { session } = useAuth();
  const [creating, setCreating] = useState(false);
  const [deleting, setDeleting] = useState<Exam | null>(null);
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  const groups = useLoad(useCallback(() => api.listGroups(false), []));
  const exams = useLoad(useCallback(() => api.listExams(null), []));

  if (!session?.activeMembership) {
    return null;
  }

  async function confirmDelete() {
    if (!deleting) return;
    setBusy(true);
    setActionError(null);
    try {
      await api.deleteExam(deleting.id);
      setToast(t("exams.deleted"));
      exams.reload();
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
        title={t("exams.title")}
        subtitle={t("exams.subtitle")}
        action={
          <Button onClick={() => setCreating(true)} disabled={!groups.data?.length}>
            {t("exams.new")}
          </Button>
        }
      />
      {actionError && <Alert>{actionError}</Alert>}
      {exams.error !== null && <ErrorState message={errorMessage(exams.error)} onRetry={exams.reload} />}
      {exams.error === null && exams.data === null && <SkeletonRows />}
      {exams.data !== null && exams.data.length === 0 && <EmptyState message={t("exams.empty")} />}
      {exams.data !== null && exams.data.length > 0 && (
        <ul className="homework-list">
          {exams.data.map((exam) => (
            <li key={exam.id} className="card homework-card exam-card">
              <div className="section-head">
                <h2>{exam.title}</h2>
                <span className={`badge ${exam.phase === "Running" ? "badge-warning" : exam.phase === "Ended" ? "badge-muted" : "badge-info"}`}>{t(`exams.phase.${exam.phase}` as TranslationKey)}</span>
              </div>
              <p className="muted small">
                {exam.groups.map((group) => group.groupName).join("، ")} · {t(`exams.timing.${exam.timing}` as TranslationKey)} ·{" "}
                {t("exams.durationShort", { minutes: String(exam.durationMinutes) })} · {t("exams.questionsShort", { count: String(exam.questionCount), score: String(exam.maxScore) })}
                {exam.randomQuestions && <> · {t("exams.randomShort")}</>}
                {exam.hasPaper && <> · {t("paper.short")}</>}
              </p>
              <p className="small">{t("exams.when", { from: formatDateTime(exam.startsAt), to: formatDateTime(exam.endsAt) })}</p>
              <div className="row-actions">
                <span className="small">
                  {t("exams.handedIn", { done: String(exam.submitted), total: String(exam.students) })}
                  {exam.waiting > 0 && <span className="badge badge-warning">{t("exams.waiting", { count: String(exam.waiting) })}</span>}
                </span>
                <Link className="btn btn-secondary btn-small" to={`/exams/${exam.id}`}>
                  {t("exams.results")}
                </Link>
                <Button variant="ghost" onClick={() => setDeleting(exam)}>
                  {t("common.delete")}
                </Button>
              </div>
            </li>
          ))}
        </ul>
      )}

      {creating && groups.data && (
        <NewExamDialog
          groups={groups.data}
          onClose={() => setCreating(false)}
          onCreated={() => {
            setCreating(false);
            setToast(t("exams.created"));
            exams.reload();
          }}
        />
      )}
      {deleting !== null && (
        <ConfirmDialog
          title={t("exams.deleteTitle")}
          body={t("exams.deleteBody", { title: deleting.title })}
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

function NewExamDialog({ groups, onClose, onCreated }: { groups: Group[]; onClose: () => void; onCreated: () => void }) {
  const { t, errorMessage } = useI18n();
  const now = new Date();
  const [title, setTitle] = useState("");
  const [groupIds, setGroupIds] = useState<number[]>([]);
  const [timing, setTiming] = useState<ExamTimingKind>("Window");
  const [startsAt, setStartsAt] = useState(localInput(now));
  const [endsAt, setEndsAt] = useState(localInput(new Date(now.getTime() + 24 * 3600 * 1000)));
  const [duration, setDuration] = useState("45");
  const [attempts, setAttempts] = useState("1");
  const [shuffleQuestions, setShuffleQuestions] = useState(true);
  const [shuffleChoices, setShuffleChoices] = useState(true);
  const [mode, setMode] = useState<"fixed" | "random" | "pdf">("fixed");
  const [paper, setPaper] = useState<{ id: number; name: string; localUrl: string } | null>(null);
  const [sheet, setSheet] = useState<AnswerSheetItem[]>([]);
  const [questionIds, setQuestionIds] = useState<number[]>([]);
  const [rules, setRules] = useState<ExamRuleInput[]>([]);
  const [chapterId, setChapterId] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const gradeLevel = groupIds.length > 0 ? groups.find((group) => group.id === groupIds[0])?.gradeLevel ?? null : null;
  const chapters = useLoad(useCallback(() => (gradeLevel === null ? Promise.resolve<Chapter[]>([]) : api.listChapters(gradeLevel)), [gradeLevel]));
  const questions = useLoad(
    useCallback(
      () =>
        gradeLevel === null || mode !== "fixed"
          ? Promise.resolve(null)
          : api.listQuestions({ gradeLevel, chapterId, topicId: null, type: null, difficulty: null, search: "", includeArchived: false, pageIndex: 1, pageSize: 100 }),
      [gradeLevel, chapterId, mode],
    ),
  );

  function toggleGroup(group: Group) {
    setGroupIds((current) => {
      if (current.includes(group.id)) return current.filter((id) => id !== group.id);
      if (gradeLevel !== null && group.gradeLevel !== gradeLevel) {
        setQuestionIds([]);
        setRules([]);
        return [group.id];
      }
      return [...current, group.id];
    });
  }

  function addRule() {
    const first = chapters.data?.[0];
    if (!first) return;
    setRules((current) => [...current, { chapterId: first.id, topicId: null, difficulty: "Medium", count: 5, pointsEach: 1 }]);
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api.createExam({
        title: title.trim(),
        groupIds,
        timing,
        startsAt: toIso(startsAt),
        endsAt: timing === "Window" ? toIso(endsAt) : null,
        durationMinutes: Number(duration) || 1,
        maxAttempts: Number(attempts) || 1,
        shuffleQuestions,
        shuffleChoices,
        questions: mode === "fixed" ? questionIds.map((id) => ({ questionId: id, points: null })) : [],
        rules: mode === "random" ? rules : [],
        paperId: mode === "pdf" ? paper?.id ?? null : null,
        answerSheet: mode === "pdf" ? sheet : [],
      });
      onCreated();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  const ready =
    title.trim().length >= 2 &&
    groupIds.length > 0 &&
    (mode === "fixed" ? questionIds.length > 0 : mode === "random" ? rules.length > 0 : paper !== null && sheet.length > 0 && sheet.every(sheetItemReady));

  return (
    <Dialog title={t("exams.new")} onClose={onClose}>
      <form onSubmit={save} noValidate className="question-form">
        {error && <Alert>{error}</Alert>}
        <Field label={t("exams.titleLabel")} value={title} onChange={(event) => setTitle(event.target.value)} maxLength={150} placeholder={t("exams.titleExample")} />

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
          <legend>{t("exams.timingLabel")}</legend>
          <label className="radio-row">
            <input type="radio" name="timing" checked={timing === "Window"} onChange={() => setTiming("Window")} /> {t("exams.timing.Window")}
          </label>
          <p className="field-hint">{t("exams.timing.WindowHint")}</p>
          <label className="radio-row">
            <input type="radio" name="timing" checked={timing === "FixedTime"} onChange={() => setTiming("FixedTime")} /> {t("exams.timing.FixedTime")}
          </label>
          <p className="field-hint">{t("exams.timing.FixedTimeHint")}</p>
          <div className="form-row">
            <Field label={t("exams.startsAt")} type="datetime-local" value={startsAt} onChange={(event) => setStartsAt(event.target.value)} />
            {timing === "Window" && <Field label={t("exams.endsAt")} type="datetime-local" value={endsAt} onChange={(event) => setEndsAt(event.target.value)} />}
            <Field label={t("exams.duration")} type="number" inputMode="numeric" min={1} max={600} value={duration} onChange={(event) => setDuration(event.target.value)} />
            <Field label={t("exams.attempts")} type="number" inputMode="numeric" min={1} max={10} value={attempts} onChange={(event) => setAttempts(event.target.value)} />
          </div>
          {mode !== "pdf" && (
            <>
              <CheckboxField label={t("exams.shuffleQuestions")} checked={shuffleQuestions} onChange={setShuffleQuestions} />
              <CheckboxField label={t("exams.shuffleChoices")} checked={shuffleChoices} onChange={setShuffleChoices} />
            </>
          )}
        </fieldset>

        <fieldset className="choices-editor">
          <legend>{t("exams.questionsLabel")}</legend>
          {gradeLevel === null ? (
            <p className="muted small">{t("homework.pickGroupFirst")}</p>
          ) : (
            <>
              <label className="radio-row">
                <input type="radio" name="mode" checked={mode === "fixed"} onChange={() => setMode("fixed")} /> {t("exams.mode.fixed")}
              </label>
              <label className="radio-row">
                <input type="radio" name="mode" checked={mode === "random"} onChange={() => setMode("random")} /> {t("exams.mode.random")}
              </label>
              <p className="field-hint">{t("exams.mode.randomHint")}</p>
              <label className="radio-row">
                <input type="radio" name="mode" checked={mode === "pdf"} onChange={() => setMode("pdf")} /> {t("exams.mode.pdf")}
              </label>

              {mode === "pdf" && <AnswerSheetEditor paper={paper} onPaper={setPaper} items={sheet} onItems={setSheet} />}

              {mode === "fixed" && (
                <>
                  <SelectField label={t("bank.chapter")} value={chapterId ?? ""} onChange={(event) => setChapterId(event.target.value === "" ? null : Number(event.target.value))}>
                    <option value="">{t("bank.allChapters")}</option>
                    {(chapters.data ?? []).map((chapter) => (
                      <option key={chapter.id} value={chapter.id}>
                        {chapter.name}
                      </option>
                    ))}
                  </SelectField>
                  <p className="small">{t("homework.questions", { count: String(questionIds.length) })}</p>
                  <ul className="pick-list">
                    {(questions.data?.data ?? []).map((question) => (
                      <li key={question.id}>
                        <label className="pick-row">
                          <input
                            type="checkbox"
                            checked={questionIds.includes(question.id)}
                            onChange={() => setQuestionIds((current) => (current.includes(question.id) ? current.filter((id) => id !== question.id) : [...current, question.id]))}
                            aria-label={t("homework.pickQuestion", { id: String(question.id) })}
                          />
                          <span>
                            <MathText text={question.text} />
                            <span className="muted small">
                              {" "}
                              · {t(`bank.type.${question.type}` as TranslationKey)} · {t(`bank.difficulty.${question.difficulty}` as TranslationKey)} · {t("bank.points", { count: String(question.points) })}
                            </span>
                          </span>
                        </label>
                      </li>
                    ))}
                  </ul>
                </>
              )}

              {mode === "random" && (
                <>
                  {rules.map((rule, index) => (
                    <div key={index} className="form-row rule-row">
                      <SelectField label={t("bank.chapter")} value={rule.chapterId} onChange={(event) => setRules((current) => current.map((r, i) => (i === index ? { ...r, chapterId: Number(event.target.value), topicId: null } : r)))}>
                        {(chapters.data ?? []).map((chapter) => (
                          <option key={chapter.id} value={chapter.id}>
                            {chapter.name}
                          </option>
                        ))}
                      </SelectField>
                      <SelectField label={t("bank.difficulty")} value={rule.difficulty} onChange={(event) => setRules((current) => current.map((r, i) => (i === index ? { ...r, difficulty: event.target.value as Difficulty } : r)))}>
                        {DIFFICULTIES.map((level) => (
                          <option key={level} value={level}>
                            {t(`bank.difficulty.${level}` as TranslationKey)}
                          </option>
                        ))}
                      </SelectField>
                      <Field label={t("exams.ruleCount")} type="number" min={1} max={50} value={String(rule.count)} onChange={(event) => setRules((current) => current.map((r, i) => (i === index ? { ...r, count: Number(event.target.value) || 1 } : r)))} />
                      <Field label={t("exams.rulePoints")} type="number" min={1} max={100} value={String(rule.pointsEach)} onChange={(event) => setRules((current) => current.map((r, i) => (i === index ? { ...r, pointsEach: Number(event.target.value) || 1 } : r)))} />
                      <Button type="button" variant="ghost" onClick={() => setRules((current) => current.filter((_, i) => i !== index))} aria-label={t("exams.removeRule", { number: String(index + 1) })}>
                        ×
                      </Button>
                    </div>
                  ))}
                  <Button type="button" variant="secondary" onClick={addRule} disabled={!chapters.data?.length}>
                    {t("exams.addRule")}
                  </Button>
                </>
              )}
            </>
          )}
        </fieldset>

        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={!ready}>
            {t("exams.create")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
