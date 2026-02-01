"use client";

export const dynamic = "force-dynamic";

import { useEffect, useMemo, useState } from "react";
import { supabase } from "../lib/supabaseClient";
import { formatMoney, formatPercent, formatDate } from "../lib/utils";

type Account = {
  account_id: string;
  name: string | null;
  current_balance: number | null;
  current_equity: number | null;
  starting_balance: number | null;
  status: string;
  last_heartbeat: string | null;
};

type ConfigRow = {
  key: string;
  data: any;
  updated_at: string;
};

export default function DashboardPage() {
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [config, setConfig] = useState<ConfigRow | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let isMounted = true;
    async function load() {
      setLoading(true);
      const { data: accountsData } = await supabase
        .from("accounts")
        .select("account_id,name,current_balance,current_equity,starting_balance,status,last_heartbeat")
        .order("account_id", { ascending: true });

      const { data: configData } = await supabase
        .from("config")
        .select("key,data,updated_at")
        .eq("key", "knightpro_v2")
        .maybeSingle();

      if (isMounted) {
        setAccounts(accountsData ?? []);
        setConfig(configData ?? null);
        setLoading(false);
      }
    }

    load();
    const id = setInterval(load, 15000);
    return () => {
      isMounted = false;
      clearInterval(id);
    };
  }, []);

  const portfolio = useMemo(() => {
    const totalBalance = accounts.reduce((sum, a) => sum + (a.current_balance ?? 0), 0);
    const totalEquity = accounts.reduce((sum, a) => sum + (a.current_equity ?? 0), 0);
    const totalStart = accounts.reduce((sum, a) => sum + (a.starting_balance ?? 0), 0);
    const pnl = totalEquity - totalStart;
    const pnlPct = totalStart > 0 ? pnl / totalStart : 0;
    return { totalBalance, totalEquity, totalStart, pnl, pnlPct };
  }, [accounts]);

  return (
    <div className="space-y-8">
      <section className="grid gap-4 md:grid-cols-4">
        <div className="card p-5">
          <div className="label">Portfolio Equity</div>
          <div className="kpi">{formatMoney(portfolio.totalEquity)}</div>
        </div>
        <div className="card p-5">
          <div className="label">Portfolio Balance</div>
          <div className="kpi">{formatMoney(portfolio.totalBalance)}</div>
        </div>
        <div className="card p-5">
          <div className="label">Portfolio PnL</div>
          <div className="kpi">{formatMoney(portfolio.pnl)}</div>
          <div className="text-sm text-slate-400">{formatPercent(portfolio.pnlPct)}</div>
        </div>
        <div className="card p-5">
          <div className="label">Trading Enabled</div>
          <div className="kpi">{config?.data?.trading_enabled ? "ON" : "OFF"}</div>
        </div>
      </section>

      <section className="card p-6">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="text-lg font-semibold">Accounts</h2>
            <p className="text-sm text-slate-400">Live status across all linked accounts.</p>
          </div>
          <div className="text-xs text-slate-500">Updated {formatDate(config?.updated_at)}</div>
        </div>

        <div className="mt-6 overflow-x-auto">
          <table className="w-full text-sm">
            <thead className="text-left text-xs uppercase text-slate-500">
              <tr>
                <th className="py-2">Account</th>
                <th>Name</th>
                <th>Status</th>
                <th>Balance</th>
                <th>Equity</th>
                <th>Heartbeat</th>
              </tr>
            </thead>
            <tbody>
              {accounts.map((account) => (
                <tr key={account.account_id} className="border-t border-slate-800">
                  <td className="py-3 font-medium">{account.account_id}</td>
                  <td>{account.name ?? "-"}</td>
                  <td className="capitalize">{account.status}</td>
                  <td>{formatMoney(account.current_balance)}</td>
                  <td>{formatMoney(account.current_equity)}</td>
                  <td>{formatDate(account.last_heartbeat)}</td>
                </tr>
              ))}
              {!loading && accounts.length === 0 && (
                <tr>
                  <td className="py-6 text-slate-500" colSpan={6}>
                    No accounts yet. Heartbeats will appear once cBots are running.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
