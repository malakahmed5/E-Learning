import { useCallback, useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import * as api from "../api/endpoints";
import type { TenantProfile } from "../api/types";
import { useAuth } from "../auth/AuthContext";
import { AppLayout, PageHeader } from "../components/layouts";
import { Alert, ErrorState, SkeletonRows } from "../components/ui";
import { useSupportUnread } from "../components/supportUnread";
import { useI18n } from "../i18n";
import type { TranslationKey } from "../i18n/ar";
import { SubscriptionCard } from "./student/SubscriptionCard";
import { MyHomeworkList } from "./student/MyHomeworkList";
import { MyExamsList } from "./student/MyExamsList";
import { teacherNavItems } from "./teacher/teacherNav";

// The first screen inside a teacher's platform.
// It reads the user's own details from that teacher's database.
export function HomePage() {
  const { t, errorMessage } = useI18n();
  const { session } = useAuth();

  const [profile, setProfile] = useState<TenantProfile | null>(null);
  const [error, setError] = useState<unknown>(null);

  const tenantId = session?.activeMembership?.tenantId;
  const supportUnread = useSupportUnread(session?.activeMembership?.role === "Student" ? "member" : null, tenantId);

  const load = useCallback(() => {
    setError(null);
    setProfile(null);
    api.getMyProfile().then(setProfile).catch(setError);
  }, []);

  // Load again when the user switches to another teacher.
  useEffect(() => {
    load();
  }, [load, tenantId]);

  // The teacher's first visit: choose how students pay before anything else (decision D4.1).
  const navigate = useNavigate();
  const isTeacher = session?.activeMembership?.role === "Teacher";
  useEffect(() => {
    if (!isTeacher) {
      return;
    }
    api.getTeacherSettings().then((settings) => {
      if (settings.paymentMode === null) {
        navigate("/setup", { replace: true });
      }
    }).catch(() => {
      // The home page still works; the question comes again next time.
    });
  }, [isTeacher, tenantId, navigate]);

  if (!session?.activeMembership) {
    return null;
  }

  const membership = session.activeMembership;
  const roleName = t(`role.${membership.role}` as TranslationKey);

  return (
    <AppLayout navItems={teacherNavItems(membership.role, membership.permissions)}>
      <PageHeader
        title={t("home.welcome", { name: session.account.fullName })}
        subtitle={t("home.youAre", { teacher: membership.tenantName, role: roleName })}
      />

      <section className="card">
        <h2>{t("home.profileTitle")}</h2>

        {error !== null && <ErrorState message={errorMessage(error)} onRetry={load} />}
        {error === null && !profile && <SkeletonRows rows={3} />}
        {profile && (
          <dl className="details">
            <div>
              <dt>{t("home.name")}</dt>
              <dd>{profile.fullName}</dd>
            </div>
            <div>
              <dt>{t("home.phone")}</dt>
              <dd dir="ltr">{profile.phoneNumber}</dd>
            </div>
            <div>
              <dt>{t("home.role")}</dt>
              <dd>{t(`role.${profile.role}` as TranslationKey)}</dd>
            </div>
          </dl>
        )}
      </section>

      {membership.role === "Student" && <SubscriptionCard />}
      {membership.role === "Student" && <MyHomeworkList />}
      {membership.role === "Student" && <MyExamsList />}
      {membership.role === "Student" && (
        <section className="card chat-card" aria-labelledby="points-card-title">
          <h2 id="points-card-title">{t("points.cardTitle")}</h2>
          <p className="muted">{t("points.cardBody")}</p>
          <Link className="btn btn-secondary" to="/my/points">
            {t("points.open")}
          </Link>
        </section>
      )}
      {membership.role === "Student" && (
        <section className="card chat-card" aria-labelledby="chat-card-title">
          <h2 id="chat-card-title">{t("chat.studentTitle")}</h2>
          <p className="muted">{t("chat.cardBody")}</p>
          <Link className="btn btn-primary" to="/my/chat">
            {t("chat.open")}
          </Link>
        </section>
      )}

      {membership.role === "Student" && (
        <section className="card chat-card" aria-labelledby="support-card-title">
          <h2 id="support-card-title">{t("support.title")}</h2>
          <p className="muted">{t("support.cardBody")}</p>
          {supportUnread > 0 && (
            <p>
              <span className="badge badge-warning">{t("support.newAnswers", { count: String(supportUnread) })}</span>
            </p>
          )}
          <Link className="btn btn-secondary" to="/support">
            {t("support.open")}
          </Link>
        </section>
      )}

      <Alert kind="info">{t("home.comingSoon")}</Alert>
    </AppLayout>
  );
}
