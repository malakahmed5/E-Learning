// Two windows of the monthly board: scanning QR cards, and adding a make-up student.

import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import * as api from "../../api/endpoints";
import type { MakeUpCandidate, ScanResult } from "../../api/types";
import { SelectField } from "../../components/shared";
import { Alert, Button, Dialog, Field } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";

// The browser's own QR reader (Chrome on Android and computers). Not every browser has it;
// then the code can still be typed.
interface DetectedBarcode {
  rawValue: string;
}
interface BarcodeDetectorLike {
  detect(source: HTMLVideoElement): Promise<DetectedBarcode[]>;
}
declare global {
  interface Window {
    BarcodeDetector?: new (options: { formats: string[] }) => BarcodeDetectorLike;
  }
}

// The same card is not sent twice within this time (the camera sees it many times a second).
const SAME_CARD_PAUSE_MS = 4000;

type ScanLine = { key: number; ok: boolean; text: string };

// Scan student cards with the phone camera: each card marks its student present today.
export function ScanDialog({ groupId, onClose }: { groupId: number; onClose: () => void }) {
  const { t, errorMessage } = useI18n();
  const videoRef = useRef<HTMLVideoElement>(null);
  const lastSeen = useRef<{ code: string; at: number } | null>(null);
  const [cameraState, setCameraState] = useState<"starting" | "on" | "unsupported" | "denied">("starting");
  const [lines, setLines] = useState<ScanLine[]>([]);
  const [typed, setTyped] = useState("");
  const [busy, setBusy] = useState(false);

  const send = useCallback(
    async (code: string) => {
      const clean = code.trim();
      if (!clean) {
        return;
      }
      const now = Date.now();
      if (lastSeen.current && lastSeen.current.code === clean && now - lastSeen.current.at < SAME_CARD_PAUSE_MS) {
        return;
      }
      lastSeen.current = { code: clean, at: now };

      setBusy(true);
      try {
        const result: ScanResult = await api.scanCard(groupId, clean);
        const text = result.alreadyMarked
          ? t("scan.already", { name: result.fullName, status: t(`board.status.${result.status}` as TranslationKey) })
          : t("scan.marked", { name: result.fullName });
        setLines((current) => [{ key: now, ok: true, text }, ...current].slice(0, 8));
        navigator.vibrate?.(80);
      } catch (error) {
        setLines((current) => [{ key: now, ok: false, text: errorMessage(error) }, ...current].slice(0, 8));
      } finally {
        setBusy(false);
      }
    },
    [groupId, t, errorMessage],
  );

  // Start the back camera and look for a QR code a few times a second.
  useEffect(() => {
    if (!window.BarcodeDetector || !navigator.mediaDevices?.getUserMedia) {
      setCameraState("unsupported");
      return;
    }
    const detector = new window.BarcodeDetector({ formats: ["qr_code"] });
    let stream: MediaStream | null = null;
    let timer = 0;
    let stopped = false;

    navigator.mediaDevices
      .getUserMedia({ video: { facingMode: "environment" } })
      .then((media) => {
        if (stopped) {
          media.getTracks().forEach((track) => track.stop());
          return;
        }
        stream = media;
        const video = videoRef.current;
        if (!video) {
          return;
        }
        video.srcObject = media;
        void video.play();
        setCameraState("on");
        timer = window.setInterval(async () => {
          if (video.readyState < 2) {
            return;
          }
          try {
            const found = await detector.detect(video);
            if (found.length > 0) {
              void send(found[0].rawValue);
            }
          } catch {
            // One bad frame is not a problem; the next one is checked a moment later.
          }
        }, 300);
      })
      .catch(() => setCameraState("denied"));

    return () => {
      stopped = true;
      window.clearInterval(timer);
      stream?.getTracks().forEach((track) => track.stop());
    };
  }, [send]);

  function submitTyped(event: FormEvent) {
    event.preventDefault();
    lastSeen.current = null;
    void send(typed);
    setTyped("");
  }

  return (
    <Dialog title={t("scan.title")} onClose={onClose} footer={<Button onClick={onClose}>{t("common.close")}</Button>}>
      {cameraState === "unsupported" && <Alert kind="info">{t("scan.unsupported")}</Alert>}
      {cameraState === "denied" && <Alert>{t("scan.denied")}</Alert>}
      <video ref={videoRef} className={cameraState === "on" ? "scan-video" : "visually-hidden"} muted playsInline aria-label={t("scan.camera")} />

      <form onSubmit={submitTyped} noValidate className="field-with-action">
        <Field label={t("scan.typeCode")} dir="ltr" autoComplete="off" value={typed} onChange={(event) => setTyped(event.target.value.toUpperCase())} />
        <Button type="submit" busy={busy} disabled={!typed.trim()}>
          {t("scan.send")}
        </Button>
      </form>

      <ul className="scan-log" aria-live="polite">
        {lines.map((line) => (
          <li key={line.key} className={line.ok ? "scan-ok" : "scan-error"}>
            {line.text}
          </li>
        ))}
      </ul>
    </Dialog>
  );
}

// A student of another group (same grade) attends a lesson of this group to make up a missed one.
export function MakeUpDialog({ groupId, lessonDates, today, onClose, onAdded }: {
  groupId: number;
  lessonDates: string[];
  today: string;
  onClose: () => void;
  onAdded: () => void;
}) {
  const { t, errorMessage, language } = useI18n();
  const [search, setSearch] = useState("");
  const [candidates, setCandidates] = useState<MakeUpCandidate[]>([]);
  const [chosen, setChosen] = useState<MakeUpCandidate | null>(null);
  const [date, setDate] = useState(lessonDates.includes(today) ? today : lessonDates[lessonDates.length - 1] ?? "");
  const [forDate, setForDate] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    // An older search that answers late must not replace the results of the newer one.
    let active = true;
    const timer = window.setTimeout(() => {
      api.listMakeUpCandidates(groupId, search.trim()).then((found) => active && setCandidates(found)).catch(() => active && setCandidates([]));
    }, 300);
    return () => {
      active = false;
      window.clearTimeout(timer);
    };
  }, [groupId, search]);

  const label = (value: string) =>
    new Date(`${value}T00:00:00Z`).toLocaleDateString(language === "ar" ? "ar-EG" : "en-GB", { weekday: "long", day: "numeric", month: "numeric", timeZone: "UTC" });

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!chosen || !date || !forDate) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api.addMakeUp({ studentId: chosen.studentId, hostGroupId: groupId, date, forDate });
      onAdded();
    } catch (addError) {
      setError(errorMessage(addError));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog title={t("makeUp.title")} onClose={onClose}>
      <form onSubmit={submit} noValidate>
        {error && <Alert>{error}</Alert>}
        <p className="muted small">{t("makeUp.help")}</p>

        {chosen === null ? (
          <>
            <Field label={t("makeUp.search")} value={search} onChange={(event) => setSearch(event.target.value)} autoFocus />
            {candidates.length === 0 ? (
              <p className="muted small">{t("makeUp.noCandidates")}</p>
            ) : (
              <ul className="column-list">
                {candidates.map((candidate) => (
                  <li key={candidate.studentId}>
                    <span>
                      <strong>{candidate.fullName}</strong>
                      <span className="muted small">
                        {candidate.groupName} · <span dir="ltr">{candidate.phoneNumber}</span>
                      </span>
                    </span>
                    <Button type="button" variant="ghost" onClick={() => setChosen(candidate)} aria-label={`${t("makeUp.choose")} ${candidate.fullName}`}>
                      {t("makeUp.choose")}
                    </Button>
                  </li>
                ))}
              </ul>
            )}
          </>
        ) : (
          <>
            <p>
              <strong>{chosen.fullName}</strong> <span className="muted small">({chosen.groupName})</span>{" "}
              <Button type="button" variant="ghost" onClick={() => setChosen(null)}>
                {t("makeUp.change")}
              </Button>
            </p>
            <SelectField label={t("makeUp.date")} value={date} onChange={(event) => setDate(event.target.value)}>
              {lessonDates.map((value) => (
                <option key={value} value={value}>
                  {label(value)}
                </option>
              ))}
            </SelectField>
            <Field label={t("makeUp.forDate")} hint={t("makeUp.forDateHint")} type="date" max={today} value={forDate} onChange={(event) => setForDate(event.target.value)} required />
          </>
        )}

        <div className="dialog-footer">
          <Button type="button" variant="ghost" onClick={onClose} disabled={busy}>
            {t("common.cancel")}
          </Button>
          <Button type="submit" busy={busy} disabled={!chosen || !date || !forDate}>
            {t("makeUp.add")}
          </Button>
        </div>
      </form>
    </Dialog>
  );
}
