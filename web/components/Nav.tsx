"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import clsx from "clsx";

const links = [
  { href: "/", label: "Dashboard" },
  { href: "/accounts", label: "Accounts" },
  { href: "/config", label: "Config" },
  { href: "/trades", label: "Trades" },
  { href: "/events", label: "Events" },
  { href: "/login", label: "Auth" }
];

export function Nav() {
  const pathname = usePathname();

  return (
    <header className="border-b border-slate-800 bg-slate-950/80 backdrop-blur">
      <div className="mx-auto flex max-w-6xl items-center justify-between px-6 py-4">
        <div>
          <div className="text-xl font-semibold tracking-tight">Knight Pro</div>
          <div className="text-xs uppercase tracking-[0.3em] text-slate-500">Mission Control</div>
        </div>
        <nav className="flex gap-4 text-sm">
          {links.map((link) => (
            <Link
              key={link.href}
              href={link.href}
              className={clsx(
                "rounded-full px-3 py-1 transition",
                pathname === link.href
                  ? "bg-slate-800 text-white"
                  : "text-slate-400 hover:text-white"
              )}
            >
              {link.label}
            </Link>
          ))}
        </nav>
      </div>
    </header>
  );
}
