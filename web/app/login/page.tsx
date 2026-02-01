"use client";

export const dynamic = "force-dynamic";

import { useEffect, useState } from "react";
import { supabase } from "../../lib/supabaseClient";

export default function LoginPage() {
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [status, setStatus] = useState<string | null>(null);
  const [sessionEmail, setSessionEmail] = useState<string | null>(null);

  useEffect(() => {
    supabase.auth.getSession().then(({ data }) => {
      setSessionEmail(data.session?.user?.email ?? null);
    });
  }, []);

  async function signIn() {
    const { error } = await supabase.auth.signInWithPassword({ email, password });
    if (error) setStatus(error.message);
    else {
      setStatus("Signed in");
      const { data } = await supabase.auth.getSession();
      setSessionEmail(data.session?.user?.email ?? null);
    }
  }

  async function signOut() {
    await supabase.auth.signOut();
    setSessionEmail(null);
  }

  return (
    <div className="mx-auto max-w-md card p-6">
      <h1 className="text-xl font-semibold">Authentication</h1>
      <p className="text-sm text-slate-400">Use your Supabase user credentials.</p>

      {sessionEmail ? (
        <div className="mt-6 space-y-4">
          <div className="text-sm">Signed in as {sessionEmail}</div>
          <button
            onClick={signOut}
            className="rounded-full border border-slate-700 px-4 py-2 text-sm hover:bg-slate-800"
          >
            Sign out
          </button>
        </div>
      ) : (
        <div className="mt-6 space-y-4">
          <input
            type="email"
            placeholder="email@domain.com"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className="w-full rounded-xl border border-slate-800 bg-slate-950 px-4 py-3 text-sm"
          />
          <input
            type="password"
            placeholder="Password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className="w-full rounded-xl border border-slate-800 bg-slate-950 px-4 py-3 text-sm"
          />
          <button
            onClick={signIn}
            className="w-full rounded-full bg-emerald-500 px-4 py-2 text-sm font-semibold text-slate-900"
          >
            Sign in
          </button>
        </div>
      )}

      {status && <div className="mt-4 text-sm text-slate-400">{status}</div>}
    </div>
  );
}
