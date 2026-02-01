// Supabase Edge Function: bot-api
// Endpoints:
// POST /bot-api/config { account_id, config_key }
// POST /bot-api/heartbeat { account_id, equity, balance, status, message }
// POST /bot-api/signal { account_id, ... }
// POST /bot-api/trade { account_id, ... }
// POST /bot-api/event { account_id, event_type, level, message, data }

import { serve } from "https://deno.land/std@0.224.0/http/server.ts";
import { createClient } from "https://esm.sh/@supabase/supabase-js@2";

const SUPABASE_URL = Deno.env.get("SUPABASE_URL")!;
const SUPABASE_SERVICE_ROLE_KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY")!;

const supabase = createClient(SUPABASE_URL, SUPABASE_SERVICE_ROLE_KEY, {
  auth: { persistSession: false },
});

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": "application/json" },
  });
}

async function hashToken(token: string): Promise<string> {
  const data = new TextEncoder().encode(token);
  const hash = await crypto.subtle.digest("SHA-256", data);
  return Array.from(new Uint8Array(hash))
    .map((b) => b.toString(16).padStart(2, "0"))
    .join("");
}

async function verifyToken(token: string, accountId: string): Promise<boolean> {
  const tokenHash = await hashToken(token);
  const { data, error } = await supabase
    .from("bot_tokens")
    .select("id")
    .eq("account_id", accountId)
    .eq("token_hash", tokenHash)
    .eq("status", "active")
    .limit(1);
  if (error) return false;
  return (data?.length ?? 0) > 0;
}

function getBearerToken(req: Request): string | null {
  const auth = req.headers.get("authorization");
  if (!auth) return null;
  const parts = auth.split(" ");
  if (parts.length !== 2 || parts[0] !== "Bearer") return null;
  return parts[1];
}

serve(async (req) => {
  try {
    const url = new URL(req.url);
    if (req.method !== "POST") return json({ error: "Method not allowed" }, 405);

    const token = getBearerToken(req);
    if (!token) return json({ error: "Missing bearer token" }, 401);

    const payload = await req.json();
    const accountId = payload?.account_id as string | undefined;
    if (!accountId) return json({ error: "Missing account_id" }, 400);

    const ok = await verifyToken(token, accountId);
    if (!ok) return json({ error: "Invalid token" }, 403);

    switch (url.pathname) {
      case "/bot-api/config": {
        const key = payload?.config_key ?? "knightpro_v2";
        const { data, error } = await supabase
          .from("config")
          .select("key,data,version,updated_at")
          .eq("key", key)
          .single();
        if (error) return json({ error: error.message }, 500);
        return json({ config: data });
      }
      case "/bot-api/heartbeat": {
        const update = {
          account_id: accountId,
          current_equity: payload?.equity ?? null,
          current_balance: payload?.balance ?? null,
          status: payload?.status ?? "active",
          last_heartbeat: new Date().toISOString(),
          last_event: payload?.message ?? null,
          updated_at: new Date().toISOString(),
        };
        const { error } = await supabase.from("accounts").upsert(update, {
          onConflict: "account_id",
        });
        if (error) return json({ error: error.message }, 500);
        return json({ ok: true });
      }
      case "/bot-api/signal": {
        const { error } = await supabase.from("signals_log").insert(payload);
        if (error) return json({ error: error.message }, 500);
        return json({ ok: true });
      }
      case "/bot-api/trade": {
        const { error } = await supabase.from("trades").insert(payload);
        if (error) return json({ error: error.message }, 500);
        return json({ ok: true });
      }
      case "/bot-api/event": {
        const { error } = await supabase.from("events").insert(payload);
        if (error) return json({ error: error.message }, 500);
        return json({ ok: true });
      }
      default:
        return json({ error: "Not found" }, 404);
    }
  } catch (err) {
    return json({ error: String(err) }, 500);
  }
});
