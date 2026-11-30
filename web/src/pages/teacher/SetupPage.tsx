import { useState } from "react";
import { useNavigate } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { PaymentMode } from "../../api/types";
import { AuthLayout } from "../../components/layouts";
import { Alert, Button } from "../../components/ui";
import { useI18n } from "../../i18n";

// The teacher's first visit (decision D4.1): how do students pay you, per month or per lesson?
// The monthly board follows this choice. It can be changed later on "My page".
export function SetupPage() {
  const { t, errorMessage } = useI18n();
  const navigate = useNavigate();
  const [choice, setChoice] = useState<PaymentMode | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function save() {
    if (!choice) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api.setPaymentMode(choice);
      navigate("/", { replace: true });
    } catch (saveError) {
      setError(errorMessage(saveError));
    } finally {
      setBusy(false);
    }
  }

  const option = (mode: PaymentMode) => (
    <label className={choice === mode ? "choice-card choice-card-active" : "choice-card"}>
      <input type="radio" name="payment-mode" value={mode} checked={choice === mode} onChange={() => setChoice(mode)} />
      <span>
        <strong>{t(`setup.${mode}`)}</strong>
        <span className="muted small">{t(`setup.${mode}.hint`)}</span>
      </span>
    </label>
  );

  return (
    <AuthLayout title={t("setup.title")} subtitle={t("setup.subtitle")}>
      {error && <Alert>{error}</Alert>}
      <fieldset className="choice-group">
        <legend className="visually-hidden">{t("setup.title")}</legend>
        {option("PerMonth")}
        {option("PerLesson")}
      </fieldset>
      <Button block onClick={save} busy={busy} disabled={!choice}>
        {t("setup.save")}
      </Button>
    </AuthLayout>
  );
}
