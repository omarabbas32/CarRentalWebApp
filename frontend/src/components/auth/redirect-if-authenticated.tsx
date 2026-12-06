"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { useEffect } from "react";
import { STAFF_ROLES, useAuth } from "@/components/providers/auth-provider";
import { adminRoutes } from "@/lib/admin-routes";
import { UserRole } from "@/lib/enums";

/**
 * Sends an already-signed-in visitor away from the auth screens.
 *
 * Returns whether a redirect is pending, so the caller can render nothing
 * rather than flashing a sign-in form at someone who is already signed in.
 *
 * `next` is read from the query string so a guarded route can round-trip:
 * `/trips` → `/login?next=%2Ftrips` → sign in → `/trips`.
 */
export function useRedirectIfAuthenticated(): boolean {
  const { session, isLoading } = useAuth();
  const router = useRouter();
  const searchParams = useSearchParams();

  const destination = session ? signInDestination(session.role, searchParams.get("next")) : null;

  useEffect(() => {
    if (isLoading || destination === null) return;
    router.replace(destination);
  }, [isLoading, destination, router]);

  return session !== null;
}

export function signInDestination(role: UserRole, next: string | null): string {
  const isStaff = STAFF_ROLES.some((staffRole) => staffRole === role);
  const home = isStaff ? adminRoutes.home : role === UserRole.Owner ? "/owner" : "/";
  const path = safeNext(next);
  const pathname = path.split(/[?#]/, 1)[0];

  if (pathname === "/" || /^\/(login|register)\/?$/.test(pathname)) return home;
  if ((pathname === adminRoutes.home || pathname.startsWith(`${adminRoutes.home}/`)) && !isStaff)
    return home;
  if ((pathname === "/owner" || pathname.startsWith("/owner/")) && role !== UserRole.Owner)
    return home;
  if (/^\/cars\/[^/]+\/book\/?$/.test(pathname) && role === UserRole.Owner)
    return home;

  return path;
}

/**
 * Only same-origin paths. An unchecked `next` is an open redirect: a crafted
 * `/login?next=https://evil.example` would bounce a freshly-signed-in user
 * off-site, which is exactly when they are least likely to notice.
 *
 * Exported so `scripts/verify-logic.ts` can pin the behaviour.
 */
export function safeNext(value: string | null): string {
  if (!value?.startsWith("/") || value.startsWith("//") || value.startsWith("/\\")) return "/";

  const origin = "https://app.invalid";
  try {
    const url = new URL(value, origin);
    if (url.origin !== origin || url.pathname.startsWith("//")) return "/";
    return `${url.pathname}${url.search}${url.hash}`;
  } catch {
    return "/";
  }
}
