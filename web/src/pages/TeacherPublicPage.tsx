import { useCallback, useState, type FormEvent } from "react";
import { Link, useParams } from "react-router-dom";
import * as api from "../api/endpoints";
import type { JoinForm, PublicGroup, TenantBranding } from "../api/types";
import { AuthLayout } from "../components/layouts";
import { CheckboxField, SelectField, useLoad } from "../components/shared";
import { Alert, Button, ErrorState, Field, LoadingScreen } from "../components/ui";
import { useI18n } from "../i18n";
import type { TranslationKey } from "../i18n/ar";
import { isEgyptianMobile, isEmail } from "../validation";
import { GRADE_LEVELS } from "./teacher/teacherNav";

// The teacher's own link (/t/<link name>): the teacher's profile (decision D1.4),
// and the sign-up form for new students (decision D2.3). No login needed.
export function TeacherPublicPage() {
  const { slug = "" } = useParams();
  const { t, errorMessage } = useI18n();
  const loadBranding = useCallback(() => api.getTenantBranding(slug), [slug]);
  const branding = useLoad<TenantBranding>(loadBranding);
  const [showForm, setShowForm] = useState(false);

  if (branding.error !== null) {
    return (
      <AuthLayout title={t("public.notFound")}>
        <ErrorState message={errorMessage(branding.error)} onRetry={branding.reload} />
      </AuthLayout>
    );
  }
  if (branding.data === null) {
    return <LoadingScreen />;
  }

  const teacher = branding.data;
  return (
    <AuthLayout title={teacher.displayName} subtitle={teacher.subject ?? undefined}>
      <div className="teacher-profile">
        {teacher.logoUrl && <img className="teacher-logo" src={teacher.logoUrl} alt={t("public.logoAlt", { name: teacher.displayName })} />}
        {teacher.photoUrl && <img className="teacher-photo" src={teacher.photoUrl} alt={t("public.photoAlt", { name: teacher.displayName })} />}
        {teacher.bio && <p className="teacher-bio">{teacher.bio}</p>}
      </div>

      {showForm ? (
        <JoinFormView slug={slug} />
      ) : (
        <div className="stack">
          <Link className="btn btn-primary btn-block" to="/login">
            {t("public.login")}
          </Link>
          <Button variant="secondary" block onClick={() => setShowForm(true)}>
            {t("public.join")}
          </Button>
          <Link className="btn btn-ghost btn-block" to={`/activate?teacher=${encodeURIComponent(slug)}`}>
            {t("public.haveCode")}
          </Link>
        </div>
      )}
    </AuthLayout>
  );
}

function JoinFormView({ slug }: { slug: string }) {
  const { t, errorMessage } = useI18n();
  const loadGroups = useCallback(() => api.listPublicGroups(slug), [slug]);
  const groups = useLoad<PublicGroup[]>(loadGroups);

  const [form, setForm] = useState<JoinForm>({
    fullName: "",
    phoneNumber: "",
    email: "",
    parentName: "",
    parentWhatsApp: "",
    parentConsent: false,
    gradeLevel: 1,
    preferredGroupId: null,
  });
  const [errors, setErrors] = useState<Partial<Record<keyof JoinForm, string>>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);

  const set = <K extends keyof JoinForm>(key: K, value: JoinForm[K]) => setForm((current) => ({ ...current, [key]: value }));
  const groupsOfGrade = (groups.data ?? []).filter((group) => group.gradeLevel === form.gradeLevel);

  async function submit(event: FormEvent) {
    event.preventDefault();
    setFormError(null);
    const found: typeof errors = {};
    if (!isEgyptianMobile(form.phoneNumber)) found.phoneNumber = t("validation.phone");
    if (!isEgyptianMobile(form.parentWhatsApp)) found.parentWhatsApp = t("validation.phone");
    if (!isEmail(form.email)) found.email = t("validation.email");
    setErrors(found);
    if (Object.keys(found).length > 0) {
      return;
    }

    setBusy(true);
    try {
      await api.submitJoinRequest(slug, { ...form, fullName: form.fullName.trim(), parentName: form.parentName.trim(), email: form.email.trim() });
      setSent(true);
    } catch (error) {
      setFormError(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  if (sent) {
    return <Alert kind="success">{t("public.sent")}</Alert>;
  }

  const canSubmit = form.fullName.trim().length >= 2 && form.parentName.trim().length >= 2 && form.phoneNumber && form.parentWhatsApp && form.email;

  return (
    <form onSubmit={submit} noValidate>
      <h3>{t("public.formTitle")}</h3>
      {formError && <Alert>{formError}</Alert>}
      <Field label={t("students.name")} value={form.fullName} onChange={(e) => set("fullName", e.target.value)} maxLength={150} required />
      <Field label={t("students.phone")} type="tel" inputMode="numeric" dir="ltr" placeholder={t("login.phonePlaceholder")} value={form.phoneNumber} onChange={(e) => set("phoneNumber", e.target.value)} error={errors.phoneNumber} required />
      <Field label={t("students.email")} hint={t("students.emailHint")} type="email" inputMode="email" dir="ltr" value={form.email} onChange={(e) => set("email", e.target.value)} error={errors.email} required />
      <SelectField label={t("groups.grade")} value={form.gradeLevel} onChange={(e) => setForm((current) => ({ ...current, gradeLevel: Number(e.target.value), preferredGroupId: null }))}>
        {GRADE_LEVELS.map((grade) => (
          <option key={grade} value={grade}>
            {t(`grade.${grade}` as TranslationKey)}
          </option>
        ))}
      </SelectField>
      <SelectField label={t("public.group")} value={form.preferredGroupId ?? ""} onChange={(e) => set("preferredGroupId", e.target.value === "" ? null : Number(e.target.value))}>
        <option value="">{t("public.anyGroup")}</option>
        {groupsOfGrade.map((group) => (
          <option key={group.id} value={group.id}>
            {group.name} — {group.lessonTimes.map((time) => t(`day.${time.split(" ")[0]}` as TranslationKey) + " " + time.split(" ")[1]).join("، ")}
          </option>
        ))}
      </SelectField>
      <Field label={t("students.parentName")} value={form.parentName} onChange={(e) => set("parentName", e.target.value)} maxLength={150} required />
      <Field label={t("students.parentPhone")} type="tel" inputMode="numeric" dir="ltr" placeholder={t("login.phonePlaceholder")} value={form.parentWhatsApp} onChange={(e) => set("parentWhatsApp", e.target.value)} error={errors.parentWhatsApp} required />
      <CheckboxField label={t("students.consent")} checked={form.parentConsent} onChange={(on) => set("parentConsent", on)} />
      <Button type="submit" block busy={busy} disabled={!canSubmit}>
        {t("public.send")}
      </Button>
    </form>
  );
}
