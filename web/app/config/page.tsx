"use client";

export const dynamic = "force-dynamic";

import { useEffect, useState } from "react";
import { supabase } from "../../lib/supabaseClient";

export default function ConfigPage() {
  const [jsonText, setJsonText] = useState("{}");
  const [status, setStatus] = useState<string | null>(null);

  useEffect(() => {
    let isMounted = true;
    async function load() {
      const { data } = await supabase
        .from("config")
        .select("key,data,version")
        .eq("key", "knightpro_v2")
        .maybeSingle();

      if (isMounted && data) {
        setJsonText(JSON.stringify(data.data, null, 2));
      }
    }

    load();
    return () => {
      isMounted = false;
    };
  }, []);

  async function save() {
    try {
      const parsed = JSON.parse(jsonText);
      const { error } = await supabase
        .from("config")
        .upsert({ key: "knightpro_v2", data: parsed, version: "v1" });
      if (error) throw error;
      setStatus("Saved successfully.");
    } catch (err) {
      setStatus(`Error: ${String(err)}`);
    }
  }

  async function toggleTrading() {
    try {
      const parsed = JSON.parse(jsonText);
      parsed.trading_enabled = !parsed.trading_enabled;
      setJsonText(JSON.stringify(parsed, null, 2));
    } catch (err) {
      setStatus(`Invalid JSON: ${String(err)}`);
    }
  }

  return (
    <div className="space-y-6">
      <section className="card p-6">
        <div className="flex items-center justify-between">
          <div>
            <h1 className="text-xl font-semibold">Config</h1>
            <p className="text-sm text-slate-400">Edit runtime configuration for all bots.</p>
          </div>
          <div className="flex gap-2">
            <button
              onClick={toggleTrading}
              className="rounded-full border border-slate-700 px-4 py-2 text-sm hover:bg-slate-800"
            >
              Toggle Trading
            </button>
            <button
              onClick={save}
              className="rounded-full bg-emerald-500 px-4 py-2 text-sm font-semibold text-slate-900"
            >
              Save
            </button>
          </div>
        </div>
        <textarea
          value={jsonText}
          onChange={(e) => setJsonText(e.target.value)}
          className="mt-6 h-[420px] w-full rounded-xl border border-slate-800 bg-slate-950 p-4 text-xs text-slate-200"
        />
        {status && <div className="mt-3 text-sm text-slate-400">{status}</div>}
      </section>
    </div>
  );
}
