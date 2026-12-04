import { useCallback, useRef, useState } from "react";
import * as api from "../../api/endpoints";
import { DIFFICULTIES, type Chapter, type Difficulty, type ImportPreview, type QuestionKind } from "../../api/types";
import { SelectField, useLoad } from "../../components/shared";
import { Alert, Button, Dialog, Field } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";
import { PreviewList } from "./importDialog";

const MAX_MATERIAL_BYTES = 20 * 1024 * 1024;

// Module 6 (docs/13: A9): the teacher's booklet for the chosen chapter. The AI writes questions from it.
export function ChapterMaterialBar({ chapter }: { chapter: Chapter }) {
  const { t, errorMessage, formatDate } = useI18n();
  const material = useLoad(useCallback(() => api.getChapterMaterial(chapter.id).catch((problem) => {
    // false = no material (null means still loading).
    if ((problem as { code?: string }).code === "Ai.MaterialNotFound") return false as const;
    throw problem;
  }), [chapter.id]));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const fileInput = useRef<HTMLInputElement | null>(null);

  async function upload(file: File) {
    setError(null);
    if (file.size > MAX_MATERIAL_BYTES) {
      setError(t("errors.Ai.MaterialTooLarge"));
      return;
    }
    setBusy(true);
    try {
      await api.uploadChapterMaterial(chapter.id, file);
      material.reload();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  }

  async function open() {
    setError(null);
    // Open the tab first (in the click), then fill it: browsers block tabs opened after waiting.
    const tab = window.open("", "_blank");
    try {
      const url = await api.chapterMaterialUrl(chapter.id);
      if (tab) tab.location.href = url;
    } catch (problem) {
      tab?.close();
      setError(errorMessage(problem));
    }
  }

  async function remove() {
    setBusy(true);
    setError(null);
    try {
      await api.deleteChapterMaterial(chapter.id);
      material.reload();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="material-bar" aria-label={t("aiMaterial.label", { name: chapter.name })} role="group">
      <input ref={fileInput} type="file" accept="application/pdf,.pdf" className="visually-hidden" aria-label={t("aiMaterial.upload")} onChange={(event) => event.target.files?.[0] && upload(event.target.files[0])} />
      <span className="small">
        📘 {t("aiMaterial.title")}:{" "}
        {material.data ? (
          <>
            <strong>{material.data.fileName}</strong> <span className="muted">({formatDate(material.data.uploadedAt)})</span>
          </>
        ) : material.data === false ? (
          <span className="muted">{t("aiMaterial.none")}</span>
        ) : null}
      </span>
      <div className="row-actions">
        {material.data && (
          <Button variant="ghost" onClick={open}>
            {t("paper.open")}
          </Button>
        )}
        <Button variant="ghost" busy={busy} onClick={() => fileInput.current?.click()}>
          {material.data ? t("aiMaterial.replace") : t("aiMaterial.upload")}
        </Button>
        {material.data && (
          <Button variant="ghost" onClick={remove} disabled={busy}>
            {t("common.delete")}
          </Button>
        )}
      </div>
      {error && <p className="field-error" role="alert">{error}</p>}
    </div>
  );
}

// Module 6 (docs/13: A9, E2): the AI writes questions; the teacher keeps the good ones.
export function GenerateQuestionsDialog({ chapters, defaultChapterId, defaultTopicId, onClose, onSaved }: {
  chapters: Chapter[];
  defaultChapterId: number | null;
  defaultTopicId: number | null;
  onClose: () => void;
  onSaved: (count: number) => void;
}) {
  const { t, errorMessage } = useI18n();
  const [chapterId, setChapterId] = useState<number>(defaultChapterId ?? chapters[0]?.id ?? 0);
  const [topicId, setTopicId] = useState<number | null>(defaultChapterId !== null ? defaultTopicId : null);
  const [count, setCount] = useState("5");
  const [type, setType] = useState<QuestionKind | "">("");
  const [difficulty, setDifficulty] = useState<Difficulty>("Medium");
  const [notes, setNotes] = useState("");
  const [preview, setPreview] = useState<ImportPreview | null>(null);
  const [kept, setKept] = useState<number[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const status = useLoad(useCallback(() => api.getAiStatus(), []));

  const chapter = chapters.find((c) => c.id === chapterId) ?? null;
  const left = status.data?.current ? status.data.current.questionsLimit - status.data.current.questionsUsed : null;
  const wanted = Math.min(Math.max(Number(count) || 0, 0), 20);

  async function generate() {
    setBusy(true);
    setError(null);
    try {
      const result = await api.generateQuestions({ chapterId, topicId, count: wanted, type: type === "" ? null : type, difficulty, notes: notes.trim() || null });
      setPreview(result);
      setKept(result.rows.map((row, index) => (row.question ? index : -1)).filter((index) => index >= 0));
      status.reload();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  async function save() {
    if (!preview) return;
    setBusy(true);
    setError(null);
    try {
      const result = await api.importQuestions(kept.map((index) => preview.rows[index].question!).filter(Boolean));
      onSaved(result.created);
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t("aiGen.title")} onClose={onClose}>
      <div className="question-form">
        {error && <Alert>{error}</Alert>}
        {status.data && !status.data.current && <Alert>{t("errors.Ai.NoPackage")}</Alert>}
        {left !== null && <p className="small" role="status">{t("aiGen.left", { left: String(left) })}</p>}

        <div className="form-row">
          <SelectField label={t("bank.chapter")} value={chapterId} onChange={(event) => { setChapterId(Number(event.target.value)); setTopicId(null); }}>
            {chapters.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </SelectField>
          <SelectField label={t("bank.topic")} value={topicId ?? ""} onChange={(event) => setTopicId(event.target.value === "" ? null : Number(event.target.value))}>
            <option value="">{t("bank.wholeChapter")}</option>
            {(chapter?.topics ?? []).filter((topic) => !topic.isArchived).map((topic) => (
              <option key={topic.id} value={topic.id}>
                {topic.name}
              </option>
            ))}
          </SelectField>
        </div>
        <div className="form-row">
          <Field label={t("aiGen.count")} type="number" inputMode="numeric" min={1} max={20} value={count} onChange={(event) => setCount(event.target.value)} />
          <SelectField label={t("bank.type")} value={type} onChange={(event) => setType(event.target.value as QuestionKind | "")}>
            <option value="">{t("aiGen.mixed")}</option>
            {(["MultipleChoice", "TrueFalse", "Written"] as QuestionKind[]).map((kind) => (
              <option key={kind} value={kind}>
                {t(`bank.type.${kind}` as TranslationKey)}
              </option>
            ))}
          </SelectField>
          <SelectField label={t("bank.difficulty")} value={difficulty} onChange={(event) => setDifficulty(event.target.value as Difficulty)}>
            {DIFFICULTIES.map((level) => (
              <option key={level} value={level}>
                {t(`bank.difficulty.${level}` as TranslationKey)}
              </option>
            ))}
          </SelectField>
        </div>
        <Field label={t("aiGen.notes")} value={notes} onChange={(event) => setNotes(event.target.value)} maxLength={500} placeholder={t("aiGen.notesExample")} />
        <p className="field-hint">{t("aiGen.hint")}</p>
        <div className="row-actions">
          <Button type="button" busy={busy && preview === null} onClick={generate} disabled={chapterId === 0 || wanted < 1 || (left !== null && left < wanted)}>
            ✨ {preview ? t("aiGen.again") : t("aiGen.generate", { count: String(wanted) })}
          </Button>
        </div>

        {preview && (
          <>
            <p className="small" role="status">
              {t("aiGen.summary", { total: String(preview.rows.length), ready: String(preview.ready) })}
            </p>
            <PreviewList preview={preview} kept={kept} setKept={setKept} rowLabel="aiGen.row" />
          </>
        )}

        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="button" busy={busy && preview !== null} disabled={!preview || kept.length === 0} onClick={save}>
            {t("import.save", { count: String(kept.length) })}
          </Button>
        </div>
      </div>
    </Dialog>
  );
}
