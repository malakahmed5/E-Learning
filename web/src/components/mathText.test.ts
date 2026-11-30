// Splitting question texts into plain text and equations (Module 5, decision E5).
import { describe, expect, it } from "vitest";
import { splitMath } from "./MathText";

describe("splitMath", () => {
  it("keeps a text without equations as one piece", () => {
    expect(splitMath("وحدة قياس المقاومة هي؟")).toEqual([{ kind: "text", value: "وحدة قياس المقاومة هي؟" }]);
  });

  it("finds equations between \\( and \\)", () => {
    expect(splitMath("احسب \\(I = \\frac{V}{R}\\) لما \\(V=12\\)")).toEqual([
      { kind: "text", value: "احسب " },
      { kind: "math", value: "I = \\frac{V}{R}" },
      { kind: "text", value: " لما " },
      { kind: "math", value: "V=12" },
    ]);
  });

  it("treats an equation that is never closed as plain text, so nothing is lost", () => {
    expect(splitMath("خطأ \\(x+1")).toEqual([{ kind: "text", value: "خطأ \\(x+1" }]);
  });

  it("handles an equation at the very start and chemistry", () => {
    expect(splitMath("\\(\\ce{H2O}\\) هو الماء")).toEqual([
      { kind: "math", value: "\\ce{H2O}" },
      { kind: "text", value: " هو الماء" },
    ]);
  });
});
