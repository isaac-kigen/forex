"use client";

export const dynamic = "force-dynamic";

import { useEffect, useState } from "react";
import { supabase } from "../../lib/supabaseClient";
import { formatMoney, formatDate } from "../../lib/utils";

type Account = {
  account_id: string;
  name: string | null;
  starting_balance: number | null;
  current_balance: number | null;
  current_equity: number | null;
  status: string;
  last_heartbeat: string | null;
  last_event: string | null;
};

export default function AccountsPage() {
  const [accounts, setAccounts] = useState<Account[]>([]);

  useEffect(() => {
    let isMounted = true;
    async function load() {
      const { data } = await supabase
        .from("accounts")
        .select(
          "account_id,name,starting_balance,current_balance,current_equity,status,last_heartbeat,last_event"
        )
        .order("account_id", { ascending: true });

      if (isMounted) setAccounts(data ?? []);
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
        <h1 className="text-xl font-semibold">Accounts</h1>
        <p className="text-sm text-slate-400">Balance, equity, and heartbeat status.</p>
      </div>

      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead className="text-left text-xs uppercase text-slate-500">
            <tr>
              <th className="py-2">Account</th>
              <th>Name</th>
              <th>Status</th>
              <th>Start</th>
              <th>Balance</th>
              <th>Equity</th>
              <th>Last Heartbeat</th>
              <th>Last Event</th>
            </tr>
          </thead>
          <tbody>
            {accounts.map((a) => (
              <tr key={a.account_id} className="border-t border-slate-800">
                <td className="py-3 font-medium">{a.account_id}</td>
                <td>{a.name ?? "-"}</td>
                <td className="capitalize">{a.status}</td>
                <td>{formatMoney(a.starting_balance)}</td>
                <td>{formatMoney(a.current_balance)}</td>
                <td>{formatMoney(a.current_equity)}</td>
                <td>{formatDate(a.last_heartbeat)}</td>
                <td>{a.last_event ?? "-"}</td>
              </tr>
            ))}
            {accounts.length === 0 && (
              <tr>
                <td className="py-6 text-slate-500" colSpan={8}>
                  No accounts found.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
