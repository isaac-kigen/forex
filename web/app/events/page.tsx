"use client";

export const dynamic = "force-dynamic";

import { useEffect, useState } from "react";
import { supabase } from "../../lib/supabaseClient";
import { formatDate } from "../../lib/utils";

type EventRow = {
  id: string;
  account_id: string | null;
  level: string;
  event_type: string;
  message: string | null;
  created_at: string;
};

export default function EventsPage() {
  const [events, setEvents] = useState<EventRow[]>([]);

  useEffect(() => {
    let isMounted = true;
    async function load() {
      const { data } = await supabase
        .from("events")
        .select("id,account_id,level,event_type,message,created_at")
        .order("created_at", { ascending: false })
        .limit(200);
      if (isMounted) setEvents(data ?? []);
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
        <h1 className="text-xl font-semibold">Events</h1>
        <p className="text-sm text-slate-400">System alerts, errors, and rule trips.</p>
      </div>
      <div className="overflow-x-auto">
        <table className="w-full text-sm">
          <thead className="text-left text-xs uppercase text-slate-500">
            <tr>
              <th className="py-2">Time</th>
              <th>Account</th>
              <th>Level</th>
              <th>Type</th>
              <th>Message</th>
            </tr>
          </thead>
          <tbody>
            {events.map((e) => (
              <tr key={e.id} className="border-t border-slate-800">
                <td className="py-3">{formatDate(e.created_at)}</td>
                <td className="font-medium">{e.account_id ?? "-"}</td>
                <td className="uppercase">{e.level}</td>
                <td>{e.event_type}</td>
                <td className="text-slate-300">{e.message ?? "-"}</td>
              </tr>
            ))}
            {events.length === 0 && (
              <tr>
                <td className="py-6 text-slate-500" colSpan={5}>
                  No events logged yet.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
