import { useEffect, useRef, useState } from "react";
import { useI18n } from "../i18n";
import { MathText } from "./MathText";
import { Button, Dialog } from "./ui";

// The equation editor (decision E5): buttons for fractions, powers, roots and symbols, with a virtual keyboard.
// MathLive is large, so it is loaded only when this dialog opens.

interface MathfieldLike extends HTMLElement {
  value: string;
}

// <math-field> is MathLive's own HTML element.
declare global {
  // eslint-disable-next-line @typescript-eslint/no-namespace
  namespace JSX {
    interface IntrinsicElements {
      "math-field": React.DetailedHTMLProps<React.HTMLAttributes<HTMLElement>, HTMLElement> & { "math-virtual-keyboard-policy"?: string };
    }
  }
}

let mathLiveReady: Promise<void> | null = null;

function loadMathLive(): Promise<void> {
  mathLiveReady ??= import("mathlive").then(({ MathfieldElement }) => {
    // The KaTeX fonts are already part of the site (MathText), and MathLive uses the same ones.
    MathfieldElement.fontsDirectory = null;
    MathfieldElement.soundsDirectory = null;
  });
  return mathLiveReady;
}

export function EquationDialog({ initial = "", onInsert, onClose }: { initial?: string; onInsert: (latex: string) => void; onClose: () => void }) {
  const { t } = useI18n();
  const field = useRef<MathfieldLike | null>(null);
  const [ready, setReady] = useState(false);
  const [failed, setFailed] = useState(false);
  const [latex, setLatex] = useState(initial);

  useEffect(() => {
    loadMathLive()
      .then(() => setReady(true))
      .catch(() => setFailed(true));
  }, []);

  useEffect(() => {
    const element = field.current;
    if (!ready || !element) {
      return;
    }
    element.value = initial;
    const onInput = () => setLatex(element.value);
    element.addEventListener("input", onInput);
    element.focus();
    return () => element.removeEventListener("input", onInput);
  }, [ready, initial]);

  return (
    <Dialog
      title={t("equation.title")}
      onClose={onClose}
      footer={
        <>
          <Button variant="ghost" onClick={onClose}>
            {t("common.cancel")}
          </Button>
          <Button onClick={() => onInsert(latex.trim())} disabled={!latex.trim()}>
            {t("equation.insert")}
          </Button>
        </>
      }
    >
      <p className="muted small">{t("equation.help")}</p>
      {failed && <p className="field-error">{t("equation.failed")}</p>}
      {ready ? (
        <div dir="ltr" className="equation-field">
          <math-field ref={field as React.Ref<HTMLElement>} aria-label={t("equation.title")} math-virtual-keyboard-policy="auto" />
        </div>
      ) : (
        !failed && <div className="skeleton-row" aria-hidden="true" />
      )}

      {/* Typing LaTeX by hand also works, for people who know it. */}
      <div className="field">
        <label htmlFor="equation-latex">{t("equation.latex")}</label>
        <input
          id="equation-latex"
          className="input"
          dir="ltr"
          value={latex}
          onChange={(event) => {
            setLatex(event.target.value);
            if (field.current) {
              field.current.value = event.target.value;
            }
          }}
        />
      </div>
      {latex.trim() && (
        <p>
          {t("equation.preview")}: <MathText text={`\\(${latex}\\)`} />
        </p>
      )}
    </Dialog>
  );
}
