import "./globals.css";
import type { Metadata } from "next";
import { AuthGate } from "../components/AuthGate";

export const metadata: Metadata = {
  title: "Knight Pro Mission Control",
  description: "Trading system control and monitoring"
};

export const dynamic = "force-dynamic";

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body className="bg-grid">
        <AuthGate>{children}</AuthGate>
      </body>
    </html>
  );
}
