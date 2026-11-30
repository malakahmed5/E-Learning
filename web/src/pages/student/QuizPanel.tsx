import { useState } from "react";
import * as api from "../../api/endpoints";
import type { Quiz, QuizQuestion, QuizResult, QuizStatus } from "../../api/types";
import { AuthImage, MathText } from "../../components/MathText";
import { Alert, Button } from "../../components/ui";
import { useI18n } from "../../i18n";

// The quiz after the homework (decision E7): a few questions drawn from the bank, graded at once.
// Passing opens the next lesson's homework; failing leaves it locked until a later try passes.
export function QuizPanel({ targetId, status, onChanged }: { targetId: number; status: QuizStatus; onChanged: () => void }) {
  const { t, errorMessage } = useI18n();
  const [quiz, setQuiz] = useState<Quiz | null>(null);
  const [answers, setAnswers] = useState<Record<number, { choiceNumber: number | null; trueFalse: boolean | null }>>({});
  const [result, setResult] = useState<QuizResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function start() {
    setBusy(true);
    setError(null);
    setResult(null);
    try {
      setQuiz(await api.startQuiz(targetId));
      setAnswers({});
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  async function finish() {
    if (!quiz) return;
    setBusy(true);
    setError(null);
    try {
      const list = quiz.questions.map((question) => ({ questionId: question.questionId, ...(answers[question.questionId] ?? { choiceNumber: null, trueFalse: null }) }));
      setResult(await api.finishQuiz(targetId, quiz.attemptId, list));
      setQuiz(null);
      onChanged();
    } catch (problem) {
      setError(errorMessage(problem));
    } finally {
      setBusy(false);
    }
  }

  const answeredAll = quiz !== null && quiz.questions.every((question) => answers[question.questionId]);

  return (
    <section className="card quiz-card" aria-labelledby="quiz-title">
      <h2 id="quiz-title">{t("quiz.title")}</h2>
      <p className="muted small">{t("quiz.rules", { count: String(status.questionCount), pass: String(status.passPercent), tries: String(status.maxAttempts) })}</p>
      {error && <Alert>{error}</Alert>}

      {result && (
        <Alert kind={result.passed ? "success" : "error"}>
          {result.passed
            ? t("quiz.passed", { score: String(result.score), max: String(result.maxScore) })
            : t("quiz.failed", { score: String(result.score), max: String(result.maxScore), left: String(result.attemptsLeft) })}
        </Alert>
      )}
      {result && (
        <ol className="question-list">
          {result.questions.map((question, index) => (
            <QuizItem key={question.questionId} targetId={targetId} number={index + 1} question={question} showResult />
          ))}
        </ol>
      )}

      {!quiz && !result && status.passed && <Alert kind="success">{t("quiz.alreadyPassed", { best: String(status.bestPercent ?? 100) })}</Alert>}
      {!quiz && !status.passed && !status.canTry && status.attemptsUsed >= status.maxAttempts && <Alert>{t("quiz.noTriesLeft")}</Alert>}
      {!quiz && status.canTry && !(result?.passed ?? false) && (
        <Button busy={busy} onClick={start}>
          {status.attemptsUsed === 0 ? t("quiz.start") : t("quiz.tryAgain", { number: String(status.attemptsUsed + 1), max: String(status.maxAttempts) })}
        </Button>
      )}

      {quiz && (
        <>
          <p className="small">{t("quiz.attempt", { number: String(quiz.attemptNumber), max: String(quiz.maxAttempts) })}</p>
          <ol className="question-list solve-list">
            {quiz.questions.map((question, index) => (
              <QuizItem
                key={question.questionId}
                targetId={targetId}
                number={index + 1}
                question={{ ...question, ...(answers[question.questionId] ?? {}) }}
                onAnswer={(answer) => setAnswers((current) => ({ ...current, [question.questionId]: answer }))}
              />
            ))}
          </ol>
          <Button busy={busy} disabled={!answeredAll} onClick={finish}>
            {t("quiz.finish")}
          </Button>
          {!answeredAll && <p className="field-hint">{t("quiz.answerAll")}</p>}
        </>
      )}
    </section>
  );
}

function QuizItem({ targetId, number, question, showResult = false, onAnswer }: {
  targetId: number;
  number: number;
  question: QuizQuestion;
  showResult?: boolean;
  onAnswer?: (answer: { choiceNumber: number | null; trueFalse: boolean | null }) => void;
}) {
  const { t } = useI18n();
  const name = `quiz-${question.questionId}`;
  return (
    <li className="question-card" aria-label={t("homework.questionNumber", { number: String(number) })}>
      <div className="question-tags">
        <span className="muted small">{t("homework.questionNumber", { number: String(number) })}</span>
        {showResult && <span className={question.isCorrect ? "badge badge-success" : "badge badge-danger"}>{question.isCorrect ? t("quiz.right") : t("quiz.wrong")}</span>}
      </div>
      <p className="question-text">
        <MathText text={question.text} />
      </p>
      {question.imageId !== null && <AuthImage path={`/api/my/homework/${targetId}/images/${question.imageId}`} alt={t("bank.picture")} />}

      {question.type === "MultipleChoice" ? (
        <fieldset className="answer-options" disabled={showResult}>
          <legend className="visually-hidden">{t("homework.questionNumber", { number: String(number) })}</legend>
          {question.choices.map((choice, index) => (
            <label
              key={index}
              className={[
                "answer-option",
                question.choiceNumber === index + 1 ? "is-chosen" : "",
                showResult && question.correctChoiceNumber === index + 1 ? "is-correct" : "",
              ].join(" ")}
            >
              <input type="radio" name={name} checked={question.choiceNumber === index + 1} onChange={() => onAnswer?.({ choiceNumber: index + 1, trueFalse: null })} />
              <MathText text={choice} />
            </label>
          ))}
        </fieldset>
      ) : (
        <fieldset className="answer-options answer-options-row" disabled={showResult}>
          <legend className="visually-hidden">{t("homework.questionNumber", { number: String(number) })}</legend>
          {[true, false].map((value) => (
            <label key={String(value)} className={["answer-option", question.trueFalse === value ? "is-chosen" : "", showResult && question.correctAnswer === value ? "is-correct" : ""].join(" ")}>
              <input type="radio" name={name} checked={question.trueFalse === value} onChange={() => onAnswer?.({ choiceNumber: null, trueFalse: value })} />
              {value ? t("bank.true") : t("bank.false")}
            </label>
          ))}
        </fieldset>
      )}
    </li>
  );
}
