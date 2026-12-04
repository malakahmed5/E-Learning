import { useCallback, useEffect, useState, type ChangeEvent } from "react";
import * as api from "../../api/endpoints";
import type { PaymentMode, TeacherProfile } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { AppLayout, PageHeader } from "../../components/layouts";
import { SelectField, useLoad } from "../../components/shared";
import { Alert, Button, ErrorState, Field, SkeletonRows, Toast } from "../../components/ui";
import { useI18n } from "../../i18n";
import { teacherNavItems } from "./teacherNav";

// Teacher only: the public profile on the teacher's link (decision D1.4) and how students pay (D4.1).
export function MyPage() {
  const { t, errorMessage } = useI18n();
  const { session } = useAuth();
  const profile = useLoad<TeacherProfile>(api.getMyBranding);
  const loadSettings = useCallback(() => api.getTeacherSettings(), []);
  const settings = useLoad(loadSettings);

  const [subject, setSubject] = useState("");
  const [bio, setBio] = useState("");
  const [paymentMode, setPaymentModeState] = useState<PaymentMode>("PerMonth");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const [current, setCurrent] = useState<TeacherProfile | null>(null);
  const clearToast = useCallback(() => setToast(null), []);

  useEffect(() => {
    if (profile.data) {
      setCurrent(profile.data);
      setSubject(profile.data.subject ?? "");
      setBio(profile.data.bio ?? "");
    }
  }, [profile.data]);

  useEffect(() => {
    if (settings.data?.paymentMode) {
      setPaymentModeState(settings.data.paymentMode);
    }
  }, [settings.data]);

  if (!session?.activeMembership) {
    return null;
  }

  async function run(action: () => Promise<TeacherProfile | void>, message: string) {
    setBusy(true);
    setError(null);
    try {
      const result = await action();
      if (result) {
        setCurrent(result);
      }
      setToast(message);
    } catch (runError) {
      setError(errorMessage(runError));
    } finally {
      setBusy(false);
    }
  }

  function upload(kind: "logo" | "photo") {
    return (event: ChangeEvent<HTMLInputElement>) => {
      const file = event.target.files?.[0];
      event.target.value = "";
      if (file) {
        void run(() => api.uploadBrandingImage(kind, file), t("myPage.imageSaved"));
      }
    };
  }

  const link = current ? `${window.location.origin}/t/${current.slug}` : "";

  return (
    <AppLayout navItems={teacherNavItems(session.activeMembership.role, session.activeMembership.permissions)}>
      <PageHeader title={t("myPage.title")} subtitle={t("myPage.subtitle")} />
      {error && <Alert>{error}</Alert>}

      <section className="card">
        <h2 className="section-title">{t("myPage.profile")}</h2>
        {profile.error !== null && <ErrorState message={errorMessage(profile.error)} onRetry={profile.reload} />}
        {profile.error === null && current === null && <SkeletonRows />}
        {current && (
          <>
            <p className="muted small">
              {t("myPage.linkIs")}{" "}
              <a href={link} target="_blank" rel="noreferrer" dir="ltr">
                {link}
              </a>
              {current.customDomain && (
                <>
                  {" · "}
                  <span dir="ltr">{current.customDomain}</span>
                </>
              )}
            </p>
            <Field label={t("myPage.subject")} value={subject} onChange={(event) => setSubject(event.target.value)} maxLength={100} />
            <div className="field">
              <label htmlFor="bio">{t("myPage.bio")}</label>
              <textarea id="bio" className="input" rows={4} maxLength={1000} value={bio} onChange={(event) => setBio(event.target.value)} />
            </div>
            <Button busy={busy} onClick={() => run(() => api.saveMyBranding({ subject: subject.trim() || null, bio: bio.trim() || null }), t("myPage.saved"))}>
              {t("common.save")}
            </Button>

            <div className="image-pickers">
              {(["logo", "photo"] as const).map((kind) => {
                const url = kind === "logo" ? current.logoUrl : current.photoUrl;
                return (
                  <div key={kind} className="image-picker">
                    <strong>{t(`myPage.${kind}`)}</strong>
                    {url ? <img src={url} alt="" /> : <span className="muted small">{t("myPage.noImage")}</span>}
                    <label className="btn btn-secondary">
                      {t("myPage.choose")}
                      <input type="file" accept="image/png,image/jpeg,image/webp" className="visually-hidden" onChange={upload(kind)} />
                    </label>
                    {url && (
                      <Button variant="ghost" disabled={busy} onClick={() => run(() => api.removeBrandingImage(kind), t("myPage.imageRemoved"))}>
                        {t("common.delete")}
                      </Button>
                    )}
                  </div>
                );
              })}
            </div>
            <p className="muted small">{t("myPage.imageRules")}</p>
          </>
        )}
      </section>

      <section className="card">
        <h2 className="section-title">{t("setup.title")}</h2>
        <SelectField label={t("myPage.paymentMode")} value={paymentMode} onChange={(event) => setPaymentModeState(event.target.value as PaymentMode)}>
          <option value="PerMonth">{t("setup.PerMonth")}</option>
          <option value="PerLesson">{t("setup.PerLesson")}</option>
        </SelectField>
        <Button busy={busy} onClick={() => run(() => api.setPaymentMode(paymentMode), t("myPage.saved"))}>
          {t("common.save")}
        </Button>
      </section>

      <Toast message={toast} onDone={clearToast} />
    </AppLayout>
  );
}
