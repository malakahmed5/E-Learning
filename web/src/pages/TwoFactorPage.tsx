import { useEffect, useState, type FormEvent } from "react";
import { Navigate, useLocation, useNavigate } from "react-router-dom";
import * as api from "../api/endpoints";
import { useAuth } from "../auth/AuthContext";
import { getDeviceId } from "../auth/deviceId";
import { AuthLayout } from "../components/layouts";
import { Alert, Button, Field } from "../components/ui";
import { useI18n } from "../i18n";
import { isSixDigitCode } from "../validation";

// The server allows a new code at most once a minute.
const RESEND_WAIT_SECONDS = 60;

// Step 2 of login for everyone: the 6-digit code that was just emailed.
export function TwoFactorPage() {
  const { t, errorMessage } = useI18n();
  const { startSession } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  // The login page passed these in memory. After a page reload they are gone on purpose.
  const challengeToken: string | undefined = location.state?.challengeToken;
  const [sentTo, setSentTo] = useState<string | null>(location.state?.codeSentTo ?? null);

  const [code, setCode] = useState("");
  const [codeError, setCodeError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [resending, setResending] = useState(false);
  const [waitSeconds, setWaitSeconds] = useState(RESEND_WAIT_SECONDS);

  // Counts down until "send again" can be used.
  useEffect(() => {
    if (waitSeconds <= 0) {
      return;
    }
    const timer = window.setTimeout(() => setWaitSeconds((seconds) => seconds - 1), 1000);
    return () => window.clearTimeout(timer);
  }, [waitSeconds]);

  if (!challengeToken) {
    return <Navigate to="/login" replace />;
  }

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);
    setNotice(null);

    if (!isSixDigitCode(code)) {
      setCodeError(t("validation.code6"));
      return;
    }
    setCodeError(null);

    setBusy(true);
    try {
      // Students must send the same device id as in the login step.
      const session = await api.verifyTwoFactor(challengeToken!, code, getDeviceId());
      startSession(session);
      navigate(session.account.mustChangePassword ? "/change-password" : "/");
    } catch (error) {
      setFormError(errorMessage(error));
      setCode("");
    } finally {
      setBusy(false);
    }
  }

  async function resend() {
    setResending(true);
    setFormError(null);
    try {
      const response = await api.resendLoginCode(challengeToken!);
      setSentTo(response.codeSentTo);
      setNotice(t("twoFactor.resent"));
      setWaitSeconds(RESEND_WAIT_SECONDS);
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setResending(false);
    }
  }

  return (
    <AuthLayout
      title={t("twoFactor.title")}
      subtitle={sentTo ? t("twoFactor.sentTo", { email: sentTo }) : t("twoFactor.subtitle")}
    >
      <form onSubmit={handleSubmit} noValidate>
        {formError && <Alert>{formError}</Alert>}
        {notice && <Alert kind="success">{notice}</Alert>}

        <Field
          label={t("twoFactor.code")}
          inputMode="numeric"
          autoComplete="one-time-code"
          dir="ltr"
          maxLength={6}
          className="input input-code"
          value={code}
          onChange={(event) => setCode(event.target.value.replace(/\D/g, ""))}
          error={codeError}
          hint={t("twoFactor.hint")}
          autoFocus
          required
        />

        <Button type="submit" block busy={busy} disabled={code.length !== 6}>
          {t("twoFactor.submit")}
        </Button>
      </form>

      <p className="auth-footer">
        <Button variant="ghost" onClick={resend} busy={resending} disabled={waitSeconds > 0}>
          {waitSeconds > 0 ? t("twoFactor.resendIn", { seconds: String(waitSeconds) }) : t("twoFactor.resend")}
        </Button>
      </p>
    </AuthLayout>
  );
}
