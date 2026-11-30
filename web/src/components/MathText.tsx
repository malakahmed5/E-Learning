import katex from "katex";
import "katex/contrib/mhchem";
import "katex/dist/katex.min.css";
import { useEffect, useMemo, useState } from "react";
import { apiBlobUrl } from "../api/client";

// Question texts keep equations in LaTeX between \( and \), for example:  احسب \(\frac{V}{R}\)
// This turns such a text into pieces: plain text, and equations drawn by KaTeX.
// Chemistry works too: \(\ce{H2O}\).

export interface MathPiece {
  kind: "text" | "math";
  value: string;
}

export function splitMath(text: string): MathPiece[] {
  const pieces: MathPiece[] = [];
  let rest = text;
  while (rest.length > 0) {
    const start = rest.indexOf("\\(");
    const end = start >= 0 ? rest.indexOf("\\)", start + 2) : -1;
    if (start < 0 || end < 0) {
      pieces.push({ kind: "text", value: rest });
      break;
    }
    if (start > 0) {
      pieces.push({ kind: "text", value: rest.slice(0, start) });
    }
    pieces.push({ kind: "math", value: rest.slice(start + 2, end) });
    rest = rest.slice(end + 2);
  }
  return pieces;
}

// Equations are drawn left-to-right even inside Arabic text.
function renderEquation(latex: string): string {
  return katex.renderToString(latex, { throwOnError: false, displayMode: false, output: "htmlAndMathml", strict: "ignore" });
}

export function MathText({ text, className }: { text: string; className?: string }) {
  const pieces = useMemo(() => splitMath(text), [text]);
  return (
    <span className={className ? `math-text ${className}` : "math-text"}>
      {pieces.map((piece, index) =>
        piece.kind === "text" ? (
          <span key={index}>{piece.value}</span>
        ) : (
          // KaTeX escapes everything it is given, so its output is safe to insert.
          <span key={index} dir="ltr" className="math-equation" dangerouslySetInnerHTML={{ __html: renderEquation(piece.value) }} />
        ),
      )}
    </span>
  );
}

// A question picture in the bank (staff).
export function QuestionPicture({ imageId, alt }: { imageId: number; alt: string }) {
  return <AuthImage path={`/api/questions/images/${imageId}`} alt={alt} />;
}

// A picture that needs the login token (question pictures, students' answer photos),
// so it cannot be a plain <img src="/api/...">.
export function AuthImage({ path, alt }: { path: string; alt: string }) {
  const [url, setUrl] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let current: string | null = null;
    let cancelled = false;
    setFailed(false);
    apiBlobUrl(path)
      .then((address) => {
        if (cancelled) {
          URL.revokeObjectURL(address);
          return;
        }
        current = address;
        setUrl(address);
      })
      .catch(() => !cancelled && setFailed(true));
    return () => {
      cancelled = true;
      if (current) {
        URL.revokeObjectURL(current);
      }
    };
  }, [path]);

  if (failed) {
    return null;
  }
  return url ? <img className="question-picture" src={url} alt={alt} /> : <div className="question-picture skeleton-row" aria-hidden="true" />;
}
