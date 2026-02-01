# Knight Pro System

Production-ready scaffold for:
- Next.js mission control UI
- Supabase schema + edge function API for bots
- cTrader cBot (multi-symbol) implementation

## Repo layout
- `web/` Next.js app
- `supabase/` migrations + edge functions
- `cbot/` cTrader Automate cBot

## Supabase setup
1. Create a Supabase project.
2. Apply migration:
   - `supabase/migrations/001_init.sql`
3. Create an admin user in Supabase Auth.
4. Insert profile row for the admin:
   ```sql
   insert into profiles (id, email, is_admin)
   values ('<auth_user_uuid>', '<email>', true);
   ```
5. Create a bot token hash for each account:
   ```sql
   insert into bot_tokens (account_id, token_hash)
   values (
     'ACC-001',
     encode(digest('RAW_BOT_TOKEN', 'sha256'), 'hex')
   );
   ```
6. Deploy the edge function in `supabase/functions/bot-api`.
   - Set function secrets:
     - `SUPABASE_URL`
     - `SUPABASE_SERVICE_ROLE_KEY`

## Next.js setup
1. Copy `.env.example` to `.env.local` in `web/` and add:
   - `NEXT_PUBLIC_SUPABASE_URL`
   - `NEXT_PUBLIC_SUPABASE_ANON_KEY`
2. Install deps and run:
   ```bash
   npm install
   npm run dev
   ```
3. Sign in at `/login` with the admin user.

## cBot setup
1. Open `cbot/KnightProMultiSymbolV2.cs` in cTrader Automate.
2. Configure parameters:
   - `AccountId` (match `accounts.account_id`)
   - `UseSupabase = true`
   - `SupabaseUrl = https://<project>.functions.supabase.co`
   - `SupabaseBotToken = RAW_BOT_TOKEN`
3. Attach to any chart; it will manage all symbols in `SymbolsCsv`.

## Notes
- Edge function endpoints:
  - `/bot-api/config`
  - `/bot-api/heartbeat`
  - `/bot-api/signal`
  - `/bot-api/trade`
  - `/bot-api/event`
- The cBot uses a local state file in your user AppData folder to persist daily lock state.
- For production: restrict Supabase Auth, enable MFA, and rotate bot tokens regularly.
