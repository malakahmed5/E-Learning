import { useEffect, useRef, useState } from "react";
import { useI18n } from "../i18n";
import { Button, ErrorState, SkeletonRows } from "./ui";

// E2: shows an exam's PDF inside the page, page by page, on any phone.
// Phones often cannot show a PDF in a frame (Android downloads it instead), so the pages are drawn with pdf.js.
// pdf.js is large: it is loaded only when a PDF exam is opened. The "legacy" build also works on older phones.
export function PdfViewer({ load, title }: { load: () => Promise<string>; title: string }) {
  const { t, errorMessage } = useI18n();
  const holder = useRef<HTMLDivElement | null>(null);
  const [url, setUrl] = useState<string | null>(null);
  const [pages, setPages] = useState(0);
  const [zoom, setZoom] = useState(1);
  const [error, setError] = useState<unknown>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let cancelled = false;
    let made: string | null = null;
    setError(null);
    load()
      .then((blobUrl) => {
        made = blobUrl;
        if (!cancelled) setUrl(blobUrl);
      })
      .catch((problem) => !cancelled && setError(problem));
    return () => {
      cancelled = true;
      if (made) URL.revokeObjectURL(made);
    };
  }, [load, attempt]);

  useEffect(() => {
    const target = holder.current;
    if (!url || !target) return;
    let cancelled = false;
    let destroy: (() => void) | null = null;

    (async () => {
      const [pdfjs, worker] = await Promise.all([import("pdfjs-dist/legacy/build/pdf.mjs"), import("pdfjs-dist/legacy/build/pdf.worker.min.mjs?url")]);
      pdfjs.GlobalWorkerOptions.workerSrc = worker.default;
      // Fonts and character maps for PDFs without their own (served at /pdfjs/, see vite.config.ts).
      const task = pdfjs.getDocument({ url, isEvalSupported: false, cMapUrl: "/pdfjs/cmaps/", cMapPacked: true, standardFontDataUrl: "/pdfjs/standard_fonts/" });
      destroy = () => void task.destroy();
      const pdf = await task.promise;
      if (cancelled) return;
      setPages(pdf.numPages);
      target.replaceChildren();
      const width = Math.max(target.clientWidth - 2, 280) * zoom;
      const ratio = window.devicePixelRatio || 1;
      for (let number = 1; number <= pdf.numPages && !cancelled; number++) {
        const page = await pdf.getPage(number);
        const base = page.getViewport({ scale: 1 });
        const viewport = page.getViewport({ scale: (width / base.width) * ratio });
        const canvas = document.createElement("canvas");
        canvas.width = Math.floor(viewport.width);
        canvas.height = Math.floor(viewport.height);
        canvas.style.width = `${Math.floor(viewport.width / ratio)}px`;
        canvas.setAttribute("role", "img");
        canvas.setAttribute("aria-label", t("paper.page", { number: String(number), total: String(pdf.numPages) }));
        canvas.className = "pdf-page";
        // The page is right-to-left; a canvas drawn in that direction shifts every letter of the PDF.
        canvas.dir = "ltr";
        target.appendChild(canvas);
        await page.render({ canvasContext: canvas.getContext("2d")!, viewport }).promise;
      }
    })().catch((problem) => !cancelled && setError(problem));

    return () => {
      cancelled = true;
      destroy?.();
    };
  }, [url, zoom, t]);

  return (
    <section className="card pdf-viewer" aria-label={title}>
      <div className="section-head">
        <h2>{title}</h2>
        <div className="row-actions">
          <Button type="button" variant="ghost" onClick={() => setZoom((z) => Math.max(0.6, z - 0.2))} aria-label={t("paper.zoomOut")} disabled={zoom <= 0.6}>
            −
          </Button>
          <Button type="button" variant="ghost" onClick={() => setZoom((z) => Math.min(2.4, z + 0.2))} aria-label={t("paper.zoomIn")} disabled={zoom >= 2.4}>
            +
          </Button>
          {url && (
            <a className="btn btn-ghost btn-small" href={url} target="_blank" rel="noreferrer">
              {t("paper.open")}
            </a>
          )}
        </div>
      </div>
      {error !== null && <ErrorState message={errorMessage(error)} onRetry={() => setAttempt((n) => n + 1)} />}
      {error === null && pages === 0 && <SkeletonRows rows={4} />}
      {pages > 0 && <p className="muted small">{t("paper.pages", { count: String(pages) })}</p>}
      <div className="pdf-pages" dir="ltr" ref={holder} />
    </section>
  );
}
