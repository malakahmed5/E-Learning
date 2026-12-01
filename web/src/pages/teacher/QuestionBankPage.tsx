import { useCallback, useEffect, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import { DIFFICULTIES, QUESTION_KINDS, type Chapter, type Difficulty, type Question, type QuestionKind } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { MathText, QuestionPicture } from "../../components/MathText";
import { CheckboxField, Pagination, useLoad } from "../../components/shared";
import { Alert, Button, Dialog, EmptyState, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { ChapterMaterialBar, GenerateQuestionsDialog } from "./aiTools";
import { ImportQuestionsDialog } from "./importDialog";
import { QuestionDialog } from "./questionDialog";
import { GRADE_LEVELS, teacherNavItems } from "./teacherNav";

const PAGE_SIZE = 20;

// Module 5, phase 1: the teacher's chapters and topics per year, and the question bank.
export function QuestionBankPage() {
  const { t, errorMessage } = useI18n();
  const { session } = useAuth();

  const [gradeLevel, setGradeLevel] = useState(1);
  const [chapterId, setChapterId] = useState<number | null>(null);
  const [topicId, setTopicId] = useState<number | null>(null);
  const [type, setType] = useState<QuestionKind | null>(null);
  const [difficulty, setDifficulty] = useState<Difficulty | null>(null);
  const [searchText, setSearchText] = useState("");
  const [search, setSearch] = useState("");
  const [showArchived, setShowArchived] = useState(false);
  const [pageIndex, setPageIndex] = useState(1);

  const [editing, setEditing] = useState<Question | "new" | null>(null);
  const [importing, setImporting] = useState(false);
  const [generating, setGenerating] = useState(false);
  const [toast, setToast] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setSearch(searchText.trim());
      setPageIndex(1);
    }, 350);
    return () => window.clearTimeout(timer);
  }, [searchText]);

  const loadChapters = useCallback(() => api.listChapters(gradeLevel, showArchived), [gradeLevel, showArchived]);
  const chapters = useLoad(loadChapters);

  const loadQuestions = useCallback(
    () => api.listQuestions({ gradeLevel, chapterId, topicId, type, difficulty, search, includeArchived: showArchived, pageIndex, pageSize: PAGE_SIZE }),
    [gradeLevel, chapterId, topicId, type, difficulty, search, showArchived, pageIndex],
  );
  const questions = useLoad(loadQuestions);

  if (!session?.activeMembership) {
    return null;
  }

  function choose(nextChapter: number | null, nextTopic: number | null) {
    setChapterId(nextChapter);
    setTopicId(nextTopic);
    setPageIndex(1);
  }

  function reloadAll() {
    chapters.reload();
    questions.reload();
  }

  async function toggleArchived(question: Question) {
    setActionError(null);
    try {
      await api.setQuestionArchived(question.id, !question.isArchived);
      setToast(question.isArchived ? t("bank.restored") : t("bank.archived"));
      reloadAll();
    } catch (error) {
      setActionError(errorMessage(error));
    }
  }

  const activeChapters = (chapters.data ?? []).filter((chapter) => !chapter.isArchived);

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader
        title={t("bank.title")}
        subtitle={t("bank.subtitle")}
        action={
          <div className="row-actions">
            <Button variant="secondary" onClick={() => setGenerating(true)} disabled={activeChapters.length === 0}>
              ✨ {t("aiGen.button")}
            </Button>
            <Button variant="secondary" onClick={() => setImporting(true)} disabled={activeChapters.length === 0}>
              {t("import.button")}
            </Button>
            <Button onClick={() => setEditing("new")} disabled={activeChapters.length === 0}>
              {t("bank.newQuestion")}
            </Button>
          </div>
        }
      />

      <div className="toolbar">
        <select
          className="input"
          aria-label={t("groups.grade")}
          value={gradeLevel}
          onChange={(event) => {
            setGradeLevel(Number(event.target.value));
            choose(null, null);
          }}
        >
          {GRADE_LEVELS.map((grade) => (
            <option key={grade} value={grade}>
              {t(`grade.${grade}` as TranslationKey)}
            </option>
          ))}
        </select>
        <CheckboxField label={t("bank.showArchived")} checked={showArchived} onChange={setShowArchived} />
      </div>

      {actionError && <Alert>{actionError}</Alert>}

      <div className="bank-layout">
        <ChaptersPanel
          gradeLevel={gradeLevel}
          chapters={chapters.data}
          error={chapters.error}
          onRetry={chapters.reload}
          chapterId={chapterId}
          topicId={topicId}
          onChoose={choose}
          onChanged={(message) => {
            setToast(message);
            reloadAll();
          }}
        />

        <section className="card bank-questions">
          {chapterId !== null && activeChapters.some((c) => c.id === chapterId) && <ChapterMaterialBar chapter={activeChapters.find((c) => c.id === chapterId)!} />}
          <div className="toolbar">
            <input className="input" type="search" aria-label={t("common.search")} placeholder={t("bank.searchPlaceholder")} value={searchText} onChange={(event) => setSearchText(event.target.value)} />
            <select
              className="input"
              aria-label={t("bank.type")}
              value={type ?? ""}
              onChange={(event) => {
                setType(event.target.value === "" ? null : (event.target.value as QuestionKind));
                setPageIndex(1);
              }}
            >
              <option value="">{t("bank.allTypes")}</option>
              {QUESTION_KINDS.map((kind) => (
                <option key={kind} value={kind}>
                  {t(`bank.type.${kind}` as TranslationKey)}
                </option>
              ))}
            </select>
            <select
              className="input"
              aria-label={t("bank.difficulty")}
              value={difficulty ?? ""}
              onChange={(event) => {
                setDifficulty(event.target.value === "" ? null : (event.target.value as Difficulty));
                setPageIndex(1);
              }}
            >
              <option value="">{t("bank.allDifficulties")}</option>
              {DIFFICULTIES.map((level) => (
                <option key={level} value={level}>
                  {t(`bank.difficulty.${level}` as TranslationKey)}
                </option>
              ))}
            </select>
          </div>

          {questions.error !== null && <ErrorState message={errorMessage(questions.error)} onRetry={questions.reload} />}
          {questions.error === null && questions.data === null && <SkeletonRows />}
          {questions.data !== null && questions.data.count === 0 && (
            <EmptyState message={activeChapters.length === 0 ? t("bank.needChapter") : t("bank.empty")} />
          )}
          {questions.data !== null && questions.data.count > 0 && (
            <>
              <p className="muted small">{t("bank.count", { count: String(questions.data.count) })}</p>
              <ol className="question-list">
                {questions.data.data.map((question) => (
                  <QuestionCard key={question.id} question={question} onEdit={() => setEditing(question)} onToggleArchived={() => toggleArchived(question)} />
                ))}
              </ol>
              <Pagination pageIndex={pageIndex} pageSize={PAGE_SIZE} totalCount={questions.data.count} onChange={setPageIndex} />
            </>
          )}
        </section>
      </div>

      {editing !== null && (
        <QuestionDialog
          question={editing === "new" ? null : editing}
          chapters={activeChapters}
          defaultChapterId={chapterId}
          defaultTopicId={topicId}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setToast(editing === "new" ? t("bank.added") : t("bank.saved"));
            setEditing(null);
            reloadAll();
          }}
        />
      )}

      {generating && (
        <GenerateQuestionsDialog
          chapters={activeChapters}
          defaultChapterId={chapterId}
          defaultTopicId={topicId}
          onClose={() => setGenerating(false)}
          onSaved={(count) => {
            setGenerating(false);
            setToast(t("import.done", { count: String(count) }));
            reloadAll();
          }}
        />
      )}
      {importing && (
        <ImportQuestionsDialog
          chapters={activeChapters}
          defaultChapterId={chapterId}
          onClose={() => setImporting(false)}
          onImported={(count) => {
            setImporting(false);
            setToast(t("import.done", { count: String(count) }));
            reloadAll();
          }}
        />
      )}
      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}

// ---------- One question in the list ----------

function QuestionCard({ question, onEdit, onToggleArchived }: { question: Question; onEdit: () => void; onToggleArchived: () => void }) {
  const { t } = useI18n();
  return (
    <li className={question.isArchived ? "question-card is-archived" : "question-card"} aria-label={t("bank.questionLabel", { id: String(question.id) })}>
      <div className="question-tags">
        <span className="badge">{t(`bank.type.${question.type}` as TranslationKey)}</span>
        <span className={`badge difficulty-${question.difficulty.toLowerCase()}`}>{t(`bank.difficulty.${question.difficulty}` as TranslationKey)}</span>
        <span className="muted small">
          {question.chapterName}
          {question.topicName ? ` · ${question.topicName}` : ""} · {t("bank.points", { count: String(question.points) })}
        </span>
        {question.isArchived && <span className="badge">{t("bank.archivedBadge")}</span>}
      </div>

      <p className="question-text">
        <MathText text={question.text} />
      </p>
      {question.imageId !== null && <QuestionPicture imageId={question.imageId} alt={t("bank.picture")} />}

      {question.type === "MultipleChoice" && (
        <ul className="choice-list">
          {question.choices.map((choice, index) => (
            <li key={index} className={choice.isCorrect ? "is-correct" : undefined}>
              {choice.isCorrect && <span className="visually-hidden">{t("bank.rightAnswer")}: </span>}
              <MathText text={choice.text} />
            </li>
          ))}
        </ul>
      )}
      {question.type === "TrueFalse" && (
        <p className="small">
          {t("bank.rightAnswer")}: <strong>{question.correctAnswer ? t("bank.true") : t("bank.false")}</strong>
        </p>
      )}
      {question.modelAnswer && (
        <p className="small muted">
          {t("bank.modelAnswer")}: <MathText text={question.modelAnswer} />
        </p>
      )}

      <div className="row-actions">
        <Button variant="ghost" onClick={onEdit}>
          {t("common.edit")}
        </Button>
        <Button variant="ghost" onClick={onToggleArchived}>
          {question.isArchived ? t("bank.restore") : t("bank.archive")}
        </Button>
      </div>
    </li>
  );
}

// ---------- Chapters and topics ----------

type NameEdit = { kind: "newChapter" } | { kind: "renameChapter"; chapter: Chapter } | { kind: "newTopic"; chapter: Chapter } | { kind: "renameTopic"; topicId: number; name: string };

function ChaptersPanel({ gradeLevel, chapters, error, onRetry, chapterId, topicId, onChoose, onChanged }: {
  gradeLevel: number;
  chapters: Chapter[] | null;
  error: unknown;
  onRetry: () => void;
  chapterId: number | null;
  topicId: number | null;
  onChoose: (chapterId: number | null, topicId: number | null) => void;
  onChanged: (message: string) => void;
}) {
  const { t, errorMessage } = useI18n();
  const [nameEdit, setNameEdit] = useState<NameEdit | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  async function run(action: () => Promise<unknown>, message: string) {
    setActionError(null);
    try {
      await action();
      onChanged(message);
    } catch (problem) {
      setActionError(errorMessage(problem));
    }
  }

  return (
    <section className="card bank-chapters" aria-label={t("bank.chapters")}>
      <div className="section-head">
        <h2>{t("bank.chapters")}</h2>
        <Button variant="secondary" onClick={() => setNameEdit({ kind: "newChapter" })}>
          {t("bank.newChapter")}
        </Button>
      </div>
      {actionError && <Alert>{actionError}</Alert>}
      {error !== null && <ErrorState message={errorMessage(error)} onRetry={onRetry} />}
      {error === null && chapters === null && <SkeletonRows rows={3} />}
      {chapters !== null && chapters.length === 0 && <p className="muted small">{t("bank.noChapters")}</p>}

      {chapters !== null && chapters.length > 0 && (
        <ul className="chapter-tree">
          <li>
            <button type="button" className={chapterId === null ? "tree-item is-active" : "tree-item"} aria-pressed={chapterId === null} onClick={() => onChoose(null, null)}>
              {t("bank.allChapters")}
            </button>
          </li>
          {chapters.map((chapter, index) => (
            <li key={chapter.id} className={chapter.isArchived ? "is-archived" : undefined}>
              <div className="tree-row">
                <button
                  type="button"
                  className={chapterId === chapter.id && topicId === null ? "tree-item is-active" : "tree-item"}
                  aria-pressed={chapterId === chapter.id && topicId === null}
                  onClick={() => onChoose(chapter.id, null)}
                >
                  {chapter.name} <span className="muted small">({chapter.questionCount})</span>
                </button>
                <span className="tree-actions">
                  {!chapter.isArchived && (
                    <>
                      <button type="button" className="icon-button" aria-label={t("bank.moveUp", { name: chapter.name })} disabled={index === 0} onClick={() => run(() => api.moveChapter(chapter.id, -1), t("bank.moved"))}>
                        ↑
                      </button>
                      <button type="button" className="icon-button" aria-label={t("bank.moveDown", { name: chapter.name })} disabled={index === chapters.length - 1 || chapters[index + 1].isArchived} onClick={() => run(() => api.moveChapter(chapter.id, 1), t("bank.moved"))}>
                        ↓
                      </button>
                      <button type="button" className="link-button small" onClick={() => setNameEdit({ kind: "newTopic", chapter })} aria-label={t("bank.addTopicTo", { name: chapter.name })}>
                        {t("bank.addTopic")}
                      </button>
                      <button type="button" className="link-button small" onClick={() => setNameEdit({ kind: "renameChapter", chapter })} aria-label={t("bank.renameItem", { name: chapter.name })}>
                        {t("bank.rename")}
                      </button>
                    </>
                  )}
                  <button
                    type="button"
                    className="link-button small"
                    onClick={() => run(() => api.setChapterArchived(chapter.id, !chapter.isArchived), chapter.isArchived ? t("bank.restored") : t("bank.archived"))}
                    aria-label={`${chapter.isArchived ? t("bank.restore") : t("bank.archive")} ${chapter.name}`}
                  >
                    {chapter.isArchived ? t("bank.restore") : t("bank.archive")}
                  </button>
                </span>
              </div>

              {chapter.topics.length > 0 && (
                <ul className="topic-list">
                  {chapter.topics.map((topic, topicIndex) => (
                    <li key={topic.id} className={topic.isArchived ? "is-archived" : undefined}>
                      <div className="tree-row">
                        <button
                          type="button"
                          className={topicId === topic.id ? "tree-item is-active" : "tree-item"}
                          aria-pressed={topicId === topic.id}
                          onClick={() => onChoose(chapter.id, topic.id)}
                        >
                          {topic.name} <span className="muted small">({topic.questionCount})</span>
                        </button>
                        <span className="tree-actions">
                          {!topic.isArchived && (
                            <>
                              <button type="button" className="icon-button" aria-label={t("bank.moveUp", { name: topic.name })} disabled={topicIndex === 0} onClick={() => run(() => api.moveTopic(topic.id, -1), t("bank.moved"))}>
                                ↑
                              </button>
                              <button type="button" className="link-button small" onClick={() => setNameEdit({ kind: "renameTopic", topicId: topic.id, name: topic.name })} aria-label={t("bank.renameItem", { name: topic.name })}>
                                {t("bank.rename")}
                              </button>
                            </>
                          )}
                          <button
                            type="button"
                            className="link-button small"
                            onClick={() => run(() => api.setTopicArchived(topic.id, !topic.isArchived), topic.isArchived ? t("bank.restored") : t("bank.archived"))}
                            aria-label={`${topic.isArchived ? t("bank.restore") : t("bank.archive")} ${topic.name}`}
                          >
                            {topic.isArchived ? t("bank.restore") : t("bank.archive")}
                          </button>
                        </span>
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </li>
          ))}
        </ul>
      )}

      {nameEdit !== null && (
        <NameDialog
          edit={nameEdit}
          gradeLevel={gradeLevel}
          onClose={() => setNameEdit(null)}
          onSaved={(message) => {
            setNameEdit(null);
            onChanged(message);
          }}
        />
      )}
    </section>
  );
}

function NameDialog({ edit, gradeLevel, onClose, onSaved }: { edit: NameEdit; gradeLevel: number; onClose: () => void; onSaved: (message: string) => void }) {
  const { t, errorMessage } = useI18n();
  const initial = edit.kind === "renameChapter" ? edit.chapter.name : edit.kind === "renameTopic" ? edit.name : "";
  const [name, setName] = useState(initial);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const title =
    edit.kind === "newChapter"
      ? t("bank.newChapterIn", { grade: t(`grade.${gradeLevel}` as TranslationKey) })
      : edit.kind === "newTopic"
        ? t("bank.newTopicIn", { name: edit.chapter.name })
        : t("bank.rename");
  const label = edit.kind === "newChapter" || edit.kind === "renameChapter" ? t("bank.chapterName") : t("bank.topicName");

  async function save(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const value = name.trim();
      if (edit.kind === "newChapter") await api.createChapter(value, gradeLevel);
      else if (edit.kind === "renameChapter") await api.renameChapter(edit.chapter.id, value);
      else if (edit.kind === "newTopic") await api.addTopic(edit.chapter.id, value);
      else await api.renameTopic(edit.topicId, value);
      onSaved(t("bank.saved"));
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={title} onClose={onClose}>
      <form onSubmit={save} noValidate>
        {error && <Alert>{error}</Alert>}
        <Field label={label} value={name} onChange={(event) => setName(event.target.value)} maxLength={150} autoFocus required placeholder={edit.kind === "newChapter" || edit.kind === "renameChapter" ? t("bank.chapterExample") : t("bank.topicExample")} />
        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={name.trim().length < 2}>
            {t("common.save")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}

