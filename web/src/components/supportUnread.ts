import { useEffect, useState } from "react";
import * as api from "../api/endpoints";

// Fired when a support conversation is read, answered or closed, so the number in the menu is counted again.
export const SUPPORT_CHANGED = "support-changed";
const REFRESH_MS = 60_000;

// How many support conversations have something new for this user. Checked every minute.
export function useSupportUnread(area: "owner" | "member" | null, tenantId: number | undefined): number {
  const [count, setCount] = useState(0);

  useEffect(() => {
    setCount(0);
    if (area === null) return;
    let active = true;
    // Only the newest answer counts: an older request may finish last.
    let latest = 0;
    const load = () => {
      const request = ++latest;
      api
        .getSupportUnread(area === "owner")
        .then((result) => active && request === latest && setCount(result.count))
        .catch(() => {
          // Not worth an error on every page; the next check tries again.
        });
    };
    load();
    const timer = window.setInterval(load, REFRESH_MS);
    window.addEventListener(SUPPORT_CHANGED, load);
    return () => {
      active = false;
      window.clearInterval(timer);
      window.removeEventListener(SUPPORT_CHANGED, load);
    };
  }, [area, tenantId]);

  return count;
}
