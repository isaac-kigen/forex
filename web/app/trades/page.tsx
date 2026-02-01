"use client";

export const dynamic = "force-dynamic";

import { useEffect, useState } from "react";
import { supabase } from "../../lib/supabaseClient";
import { formatDate, formatMoney } from "../../lib/utils";

type Trade = {
  id: string;
  account_id: string;
  symbol: string;
  direction: string;
  entry: number | null;
  sl: number | null;
  tp: number | null;
  result_r: number | null;
  pnl: number | null;
  open_time: string | null;
  close_time: string | null;
  status: string;
};

export default function TradesPage() {
  const [trades, setTrades] = useState<Trade[]>([]);

  useEffect(() => {
    let isMounted = true;
    async function load() {
      const { data } = await supabase
        .from("trades")
        .select(
          "id,account_id,symbol,direction,entry,sl,tp,result_r,pnl,open_time,close_time,status"
        )
        .order("created_at", { ascending: false })
        .limit(200);
      if (isMounted) setTrades(data ?? []);
    }

    load();
    const id = setInterval(load, 20000);
    return () => {
      isMounted = false;
      clearInterval(id);
    };
  }, []);

  return (
    <div className="card p-6">
      <div className="mb-6">
        <h1 className="text-xl font-semibold">Trades</h1>
        <p className="text-sm text-slate-400">Latest 200 trades across all accounts.</p>
      </div>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead className="text-left text-xs uppercase text-slate-500">
            <tr>
              <th className="py-2">Time</th>
              <th>Account</th>
              <th>Symbol</th>
              <th>Dir</th>
              <th>Entry</th>
              <th>SL</th>
              <th>TP</th>
              <th>PnL</th>
              <th>R</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            {trades.map((t) => (
              <tr key={t.id} className="border-t border-slate-800">
                <td className="py-3">{formatDate(t.open_time)}</td>
                <td className="font-medium">{t.account_id}</td>
                <td>{t.symbol}</td>
                <td className="uppercase">{t.direction}</td>
                <td>{t.entry ?? "-"}</td>
                <td>{t.sl ?? "-"}</td>
                <td>{t.tp ?? "-"}</td>
                <td>{formatMoney(t.pnl)}</td>
                <td>{t.result_r ?? "-"}</td>
                <td className="capitalize">{t.status}</td>
              </tr>
            ))}
            {trades.length === 0 && (
              <tr>
                <td className="py-6 text-slate-500" colSpan={10}>
                  No trades logged yet.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
