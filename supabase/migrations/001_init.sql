-- Core schema for Knight Pro mission control

create extension if not exists pgcrypto;

-- Profiles for dashboard access
create table if not exists profiles (
  id uuid primary key references auth.users(id) on delete cascade,
  email text,
  is_admin boolean not null default false,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table if not exists config (
  key text primary key,
  data jsonb not null,
  version text not null default 'v1',
  updated_at timestamptz not null default now()
);

create table if not exists accounts (
  account_id text primary key,
  name text,
  starting_balance numeric(18,2),
  current_balance numeric(18,2),
  current_equity numeric(18,2),
  status text not null default 'active',
  last_heartbeat timestamptz,
  last_event text,
  updated_at timestamptz not null default now()
);

create table if not exists signals_log (
  id uuid primary key default gen_random_uuid(),
  created_at timestamptz not null default now(),
  account_id text,
  symbol text not null,
  direction text,
  passed_trend boolean,
  passed_pullback boolean,
  passed_spread boolean,
  passed_risk boolean,
  passed_session boolean,
  atr numeric(18,8),
  spread numeric(18,8),
  median_spread numeric(18,8),
  entry numeric(18,8),
  sl numeric(18,8),
  tp numeric(18,8),
  volume numeric(18,2),
  reason_code text
);

create table if not exists trades (
  id uuid primary key default gen_random_uuid(),
  created_at timestamptz not null default now(),
  account_id text not null,
  symbol text not null,
  direction text not null,
  entry numeric(18,8),
  sl numeric(18,8),
  tp numeric(18,8),
  result_r numeric(18,4),
  pnl numeric(18,2),
  open_time timestamptz,
  close_time timestamptz,
  slippage numeric(18,8),
  spread_at_entry numeric(18,8),
  status text not null default 'open'
);

create table if not exists events (
  id uuid primary key default gen_random_uuid(),
  created_at timestamptz not null default now(),
  account_id text,
  level text not null default 'info',
  event_type text not null,
  message text,
  data jsonb
);

-- Bot tokens for edge function auth (hashed)
create table if not exists bot_tokens (
  id uuid primary key default gen_random_uuid(),
  account_id text not null,
  token_hash text not null,
  status text not null default 'active',
  created_at timestamptz not null default now()
);

create index if not exists idx_signals_account_time on signals_log(account_id, created_at desc);
create index if not exists idx_trades_account_time on trades(account_id, created_at desc);
create index if not exists idx_events_account_time on events(account_id, created_at desc);

-- RLS
alter table profiles enable row level security;
alter table config enable row level security;
alter table accounts enable row level security;
alter table signals_log enable row level security;
alter table trades enable row level security;
alter table events enable row level security;
alter table bot_tokens enable row level security;

-- profiles: user can read own profile
create policy "profiles_select_own" on profiles
  for select using (auth.uid() = id);

-- profiles: admin update own profile only
create policy "profiles_update_own" on profiles
  for update using (auth.uid() = id);

-- admin gate
create or replace function public.is_admin()
returns boolean
language sql
stable
as $$
  select exists (select 1 from profiles p where p.id = auth.uid() and p.is_admin = true);
$$;

-- config: read for authenticated users, write for admins
create policy "config_select_auth" on config
  for select using (auth.role() = 'authenticated');

create policy "config_upsert_admin" on config
  for insert with check (public.is_admin());

create policy "config_update_admin" on config
  for update using (public.is_admin());

-- accounts: read for authenticated, write for admins
create policy "accounts_select_auth" on accounts
  for select using (auth.role() = 'authenticated');

create policy "accounts_upsert_admin" on accounts
  for insert with check (public.is_admin());

create policy "accounts_update_admin" on accounts
  for update using (public.is_admin());

-- signals_log: read for authenticated, write for admins
create policy "signals_select_auth" on signals_log
  for select using (auth.role() = 'authenticated');

create policy "signals_insert_admin" on signals_log
  for insert with check (public.is_admin());

-- trades: read for authenticated, write for admins
create policy "trades_select_auth" on trades
  for select using (auth.role() = 'authenticated');

create policy "trades_insert_admin" on trades
  for insert with check (public.is_admin());

create policy "trades_update_admin" on trades
  for update using (public.is_admin());

-- events: read for authenticated, write for admins
create policy "events_select_auth" on events
  for select using (auth.role() = 'authenticated');

create policy "events_insert_admin" on events
  for insert with check (public.is_admin());

-- bot_tokens: only admins can read/write
create policy "bot_tokens_select_admin" on bot_tokens
  for select using (public.is_admin());

create policy "bot_tokens_insert_admin" on bot_tokens
  for insert with check (public.is_admin());

create policy "bot_tokens_update_admin" on bot_tokens
  for update using (public.is_admin());

-- Seed default config
insert into config (key, data, version)
values (
  'knightpro_v2',
  '{
    "risk_per_trade": 0.003,
    "session_start": 12,
    "session_end": 19,
    "cancel_pendings_hour": 20,
    "enabled_symbols": ["EURUSD","GBPUSD","USDJPY","AUDUSD","USDCAD","USDCHF"],
    "spread_floors": {
      "EURUSD": 1.2,
      "USDJPY": 1.5,
      "GBPUSD": 2.0,
      "AUDUSD": 1.8,
      "USDCAD": 2.0,
      "USDCHF": 2.0
    },
    "trading_enabled": true
  }'::jsonb,
  'v1'
)
on conflict (key) do nothing;
