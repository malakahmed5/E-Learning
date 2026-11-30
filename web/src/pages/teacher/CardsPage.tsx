import { QRCodeSVG } from "qrcode.react";
import { useCallback } from "react";
import { useSearchParams } from "react-router-dom";
import * as api from "../../api/endpoints";
import type { StudentCard } from "../../api/types";
import { useAuth } from "../../auth/AuthContext";
import { useLoad } from "../../components/shared";
import { Button, ErrorState, LoadingScreen } from "../../components/ui";
import { useI18n } from "../../i18n";
import type { TranslationKey } from "../../i18n/ar";

// Printable QR cards of one group (decision D2.4). The QR holds the student's card code;
// the assistant scans it from the board to mark attendance.
export function CardsPage() {
  const { t, errorMessage } = useI18n();
  const { session } = useAuth();
  const [params] = useSearchParams();
  const groupId = Number(params.get("groupId"));
  const load = useCallback(() => api.listStudentCards(groupId), [groupId]);
  const cards = useLoad<StudentCard[]>(load);

  if (cards.error !== null) {
    return <ErrorState message={errorMessage(cards.error)} onRetry={cards.reload} />;
  }
  if (cards.data === null) {
    return <LoadingScreen />;
  }

  const teacherName = session?.activeMembership?.tenantName ?? "";
  const logo = session?.activeMembership?.tenantLogoUrl ?? null;

  return (
    <div className="cards-page">
      <div className="cards-toolbar no-print">
        <h1>{t("cards.title", { count: String(cards.data.length) })}</h1>
        <p className="muted">{t("cards.help")}</p>
        <Button onClick={() => window.print()}>{t("cards.print")}</Button>
      </div>
      <div className="cards-grid">
        {cards.data.map((card) => (
          <article key={card.studentId} className="student-card">
            <header>
              {logo && <img src={logo} alt="" />}
              <strong>{teacherName}</strong>
            </header>
            <QRCodeSVG value={card.cardCode} size={112} level="M" includeMargin />
            <div>
              <strong className="student-card-name">{card.fullName}</strong>
              <span className="small">
                {card.groupName} · {t(`grade.${card.gradeLevel}` as TranslationKey)}
              </span>
              <code dir="ltr" className="small">
                {card.cardCode}
              </code>
            </div>
          </article>
        ))}
      </div>
    </div>
  );
}
