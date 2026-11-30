import { useEffect, useState, type ReactNode } from "react";
import { Navigate } from "react-router-dom";
import * as api from "../api/endpoints";
import { useAuth } from "../auth/AuthContext";
import { LoadingScreen } from "../components/ui";

// The platform's own addresses. Any other address may be a teacher's own domain (decision D1.4).
// Set VITE_MAIN_HOSTS (comma separated) when the platform gets its real domain.
const MAIN_HOSTS = (import.meta.env.VITE_MAIN_HOSTS ?? "localhost,127.0.0.1").split(",").map((host: string) => host.trim().toLowerCase());

// On a teacher's own domain, a visitor who is not logged in starts on that teacher's page.
export function DomainStart({ children }: { children: ReactNode }) {
  const { session } = useAuth();
  const host = window.location.hostname.toLowerCase();
  const onMainHost = MAIN_HOSTS.includes(host);
  const [slug, setSlug] = useState<string | null | undefined>(onMainHost || session ? null : undefined);

  useEffect(() => {
    if (slug !== undefined) {
      return;
    }
    api.findTenantByDomain(host).then((branding) => setSlug(branding.slug)).catch(() => setSlug(null));
  }, [host, slug]);

  if (slug === undefined) {
    return <LoadingScreen />;
  }
  if (slug) {
    return <Navigate to={`/t/${slug}`} replace />;
  }
  return <>{children}</>;
}
