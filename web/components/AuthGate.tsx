"use client";

import { useEffect, useMemo, useState } from "react";
import { usePathname, useRouter } from "next/navigation";
import { supabase } from "../lib/supabaseClient";
import { Nav } from "./Nav";

export function AuthGate({ children }: { children: React.ReactNode }) {
  const router = useRouter();
  const pathname = usePathname();
  const isLogin = useMemo(() => pathname === "/login", [pathname]);
  const [loading, setLoading] = useState(true);
  const [hasSession, setHasSession] = useState(false);

  useEffect(() => {
    let isMounted = true;

    supabase.auth.getSession().then(({ data }) => {
      if (!isMounted) return;
      const authed = Boolean(data.session);
      setHasSession(authed);
      setLoading(false);
      if (!authed && !isLogin) router.replace("/login");
      if (authed && isLogin) router.replace("/");
    });

    const { data } = supabase.auth.onAuthStateChange((_event, session) => {
      const authed = Boolean(session);
      setHasSession(authed);
      if (!authed && !isLogin) router.replace("/login");
      if (authed && isLogin) router.replace("/");
    });

    return () => {
      isMounted = false;
      data.subscription.unsubscribe();
    };
  }, [isLogin, router]);

  if (loading) {
    return (
      <div className="min-h-screen bg-grid">
        <main className="mx-auto flex max-w-6xl items-center justify-center px-6 py-10 text-sm text-slate-400">
          Checking session…
        </main>
      </div>
    );
  }

  if (!hasSession && !isLogin) {
    return (
      <div className="min-h-screen bg-grid">
        <main className="mx-auto flex max-w-6xl items-center justify-center px-6 py-10 text-sm text-slate-400">
          Redirecting to login…
        </main>
      </div>
    );
  }

  if (isLogin) {
    return (
      <div className="min-h-screen">
        <main className="mx-auto max-w-6xl px-6 py-10">{children}</main>
      </div>
    );
  }

  return (
    <div className="min-h-screen">
      <Nav />
      <main className="mx-auto max-w-6xl px-6 py-10">{children}</main>
    </div>
  );
}
