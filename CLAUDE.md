# CLAUDE.md — Leicester Bhangra Classes (LBC) website

Context for anyone (human or Claude) picking this project up. How-to-run and the full settings table live in `README.md`; this file records **what was agreed, why, and where things stand**.

## Working rules (always follow — main session or the `lbc` agent)
1. **Live data needs explicit approval.** Before any add, update or delete against the live Azure tables (storage account `stlbclivewyw9ce` — via scripts, `az storage`, the live `/api/manage/*` endpoints, or anything else), state exactly which rows/places/classes/members will change and get the developer's "yes" for *that* change. Approval for one change does not cover the next. Reading live data is fine without asking. Local Azurite data is not live. **Dev** (`swa-lbc`, storage `stlbc2d8cxf9r`) is not live either: test data there may be changed when the task calls for it, but say what will change, and ask before deleting. Always check which environment a command names.
2. **Live settings and deploys need approval too:** changing SWA app settings or Azure resources (Dev or Live), or running the deploy workflow. Pushing to `main` deploys Dev.
3. **Keep this file current — but only for changes that are kept.** The developer often tries changes and discards them, so:
   - **Code/content changes:** don't touch this file while working. Update it only when the developer asks to commit and push, and include the update in that same commit. Discarded changes never reach this file.
   - **Live data / settings / Azure changes** (no push involved; they take effect immediately): update this file once the approved change has been applied successfully.
   - What to update: the relevant sections (rules, decisions, infrastructure, status, content to confirm), plus a dated line in the change log at the bottom. Remove anything no longer true. Never record secrets, tokens or connection strings.
4. Commit/push only when asked. Commits use the developer's personal email (already in local git config).
5. Never print secrets in chat; read them from `az staticwebapp appsettings list -n swa-lbc -g rg-lbc` (Dev) or `-n swa-lbc-live -g rg-lbc-live` (Live) into variables.
6. `.claude/settings.json` has `ask` permission rules (az storage, appsettings set/delete, resource deletes, `gh workflow run`, `dotnet run`, anything naming either storage account, `TABLES_CONNECTION_STRING`/`LBC_TABLES`, or the live `/api/manage` URL) so these always prompt. Don't work around them; add a rule if a new live-write path appears.
7. One-off data scripts go in the session scratchpad, not the repo. Pattern that works: a .NET file-based app (`dotnet run x.cs`) with `#:project ...\Lbc.Infrastructure.csproj`, `#:package Microsoft.Extensions.*@10.0.16`, `#:property PublishAot=false`, connection string from env var, calling `ScheduleAdminService`/repositories so rows match the app's shape.

## The project
Website for Leicester Bhangra Classes ("Britain's largest Bhangra school": weekly classes in 8 English cities (Bedford, Coventry, Derby from 4 February 2027, Kettering, Leicester, Northampton, Nottingham, Wolverhampton), workshops, event performances). Built by a senior .NET developer for the client. Inputs from the client:
- Design template: Claude Design canvas `https://claude.ai/artifact/L9Ei5yU96vLyYANu5Youkp` (9 boards: Home, Workshops, Locations, Sign Up, Book Us, Charity, Reviews, Shop, Contact). Yellow `#FFD400` / black `#0B0B0B`, Anton (display) + Inter (body). Recreated as classes in `src/web/src/css/site.css`.
- Content document `wesbite content page.docx` (page copy, venues, prices, artists, "trusted by", charities, press links). Copy has been transcribed into the `.njk` pages.
- Change request `08122026 UPDATE.docx` (17 pages, worked through one item at a time; progress under "Client update December 2026").

## Agreed business rules (from the client via the developer)
- **Pay As You Go £7.50:** customer chooses place → weekly class → date and is **booked straight away — no online payment; they pay at the class** (status `PayAtClass`; developer's change 2026-11-22, client to confirm and say how the teacher takes payment). Booking for a specific class; **no capacity limits**; one booking per email per class date. Guest booking (name, email, phone); confirmation email (sent immediately) says "pay at the class" and includes a "create your account" link. The old pay-online PAYG path (`Pending`→`Paid` via `OneOffPaid` webhook) is still in `PaymentEventProcessor` but nothing starts it.
- **Memberships (monthly):** Bronze £25 = unlimited Beginners in **one chosen city** (home venue); Silver £35 = unlimited Beginners, all cities; Gold £45 = Beginners + advanced, all cities, plus perks.
  - Perks shown on Sign Up (client, December 2026): Bronze and Silver go on the Super 12 list for the end-of-year competition (subject to ticket purchase, 6 months' membership); Silver also gets one party ticket reserved in their name; Gold gets a free VIP party seat (on Gold by June 2027, 6 months' membership, one seat). Gold's "preferential base rates" perk was removed. Terms are in `#membership-terms` on Sign Up; the June 2027 date needs updating each year. The system doesn't check any of this.
- **Members never book.** They turn up; the teacher checks names. The system does **not** enforce tier/city eligibility.
- **Admin** manages places and weekly schedules ("every Monday 7pm"), skip dates (bank holidays), sees the class register (confirmed PAYG with "Collect £7.50" for pay-at-class + eligible members), changes a Bronze member's home city, cancels memberships, reads enquiries. Admin does all member operations.
- Member account area: current membership + upcoming/past PAYG bookings. **No self-service cancel/upgrade** (maybe later; cancellation rules still undecided). No sign-up form: an account exists once someone books or joins (password set from the emailed link or "Forgotten password?"). Way in: "My account" in the yellow top bar on wider screens (desktop nav has no room); the hamburger menu and footer also link it. On phones (≤720px) the yellow top bar is hidden: My account, phone and email are at the bottom of the hamburger menu and in the footer.
- Not needed: SMS/reminders, under-18 handling, migrating existing members, teacher logins.
- Shop: "coming soon" page only for now (phase 2).

## Technical decisions (and why)
- **Hosting: Azure Static Web Apps Free + managed Functions API + Azure Table Storage** — cheapest option; developer previously used Fly.io for APIs but SWA managed functions cover it at £0.
- **.NET 10 isolated** Functions (`apiRuntime: dotnet-isolated:10.0`) — .NET 8/9 support on SWA ended 10 Nov 2026.
- **Payment gateway is provider-neutral** (now only used for memberships) (`IPaymentGateway`, `src/Lbc.Core/Payments/Payments.cs`). Gateway only collects money via hosted checkout; **our tables are the source of truth**. Our reference (`BK|classId|yyyyMMdd|bookingId` or `MS|membershipId`) is passed to the gateway and must come back on every webhook (`ParseWebhookAsync` returns a list — providers batch events). With no provider configured, `UnconfiguredPaymentGateway` refuses checkouts.
- **Memberships: GoCardless Bacs Direct Debit** (developer's choice 2026-11-22 — cheapest, ~1% + 20p, free recurring). `GoCardlessPaymentGateway` (raw REST, no SDK): Billing Request (mandate only, ref + amount in metadata) + hosted Billing Request Flow → webhook `billing_requests.fulfilled` creates the monthly Subscription (idempotency key = mandate id) → `RecurringStarted`. Payments confirmed/failed → renewed/failed; subscription/mandate cancelled → cancelled. **Membership is Active as soon as the Direct Debit is set up** (not after the first payment clears — client to confirm). Collection day = GoCardless default. If set-up completes after admin cancelled, the processor cancels the subscription. The mandate request carries a `description` ("Bronze membership: £25 per month") so GoCardless's page shows the price. Bacs **can't** attach the subscription to the billing request (`subscription_request` → `request_type_not_supported_by_scheme`, checked in sandbox 2026-12-02), so our webhook creating it is required. Sandbox-tested 2026-12-02: set-up → subscription created → membership Active; payment confirmed → period end moved on (all webhooks 200).
- **Known gap:** memberships created while `Payments__Provider=Fake` have `fake_sub_*` subscription ids; Admin → cancel on them will fail with GoCardless on (GoCardless returns not found). Fix in code (skip `fake_*` / treat not-found as cancelled) or cancel those rows by hand.
- `Payments__Provider=Fake`: memberships go to `/dev/fake-direct-debit.html` (neutral demo of the Direct Debit page for showing the client; bank details are never sent) and PAYG legacy to `/dev/fake-pay.html`.
- **Own auth**: HMAC JWT in an httpOnly/Secure/SameSite=Strict cookie (`lbc_session`), PBKDF2 passwords via ASP.NET Identity's `PasswordHasher`. **No Entra ID** (developer's explicit choice). State-changing endpoints require `application/json` (CSRF defence).
- **Own email**: MailKit over the client's SMTP mailbox. **No Azure Communication Services** (developer's explicit choice).
- **Admin gets every email** (developer's request 2026-12-01): enquiries go to `Site__AdminEmail`, and for every booking, membership started and payment failed the admin gets its own notice (`EmailMessage.AdminCopySubject`/`AdminCopyHtml`, built in `EmailTemplates` with `AdminNotice`, sent by `SmtpEmailSender` after the customer's mail, reply-to the customer). Subjects like `New booking: <name>, <class>, <date>`, `New Bronze member: <name>`, `Payment failed: <name> (Bronze membership)`; bodies give the customer's details and what to do next. Notices leave out the "create your account" link, and password reset/set-up emails are **not** copied, so the admin inbox can't be used to sign in as a customer. The admin address stays an app setting (`Site__AdminEmail`), not editable in the admin area (developer's choice).
- **Frontend: plain HTML/CSS + vanilla JS modules, Eleventy only for the shared header/footer layout.** No SPA framework (SEO, simplicity). Developer chose this over Blazor/Astro.
- Admin API routes are under `/api/manage/*` because Azure Functions reserves `/admin`.
- Venues/classes live in Table Storage; `_data/venues.json` is only a build-time fallback for SEO on the Locations page and is replaced at runtime by `/api/venues`. Places are always listed A to Z by city (`CatalogService`; `SortOrder` is only a tie-break and is no longer editable in admin). A place whose `StartsOn` is in the future shows "Coming soon in <month>" and "Register now" on Locations, and can be booked from that date.
- Numbers that count up: add `data-count-up` to an element whose text holds the final number (`js/site.js`; skipped for reduced motion).
- Social links (footer) and each city's Instagram account (button on the Locations cards, also used by `js/locations.js`) live in `_data/site.json` (`social`, `instagram`). Prices charged come from config (`Pricing__*`); prices shown in page copy are text and must be kept in step manually.
- First admin: `POST /api/manage/bootstrap` with header `x-bootstrap-key` = `ADMIN_BOOTSTRAP_KEY`; returns `setPasswordUrl` (needed because email is log-only at first). Refuses once an admin exists. Then `/admin/` → "Load the 8 places" seeds venues from `SeedService`.

## Code map
- `src/Lbc.Core` — entities, services (`CheckoutService`, `PaymentEventProcessor`, `AccountService`, `ScheduleAdminService`, `MemberAdminService`, `CatalogService`, `ScheduleCalculator`), interfaces.
- `src/Lbc.Infrastructure` — Table Storage repos (`Tables/TableRepositories.cs`), JWT/passwords (`Security.cs`), SMTP (`Email.cs`), fake gateway, Turnstile, DI (`DependencyInjection.cs`).
- `src/api/Lbc.Api` — thin HTTP functions; `Http/ApiHost.cs` does JSON parsing, error mapping and cookie auth.
- `src/web` — Eleventy: `src/*.njk` pages, `src/js/*.js`, `src/css/site.css`, `src/staticwebapp.config.json` (CSP, headers, apiRuntime). Phone sizes live in the `@media (max-width: 720px)` block at the end of `site.css` (smaller type and spacing, 2-per-row stats and choice tiles; form inputs stay 16px so iOS doesn't zoom). `book.js` scrolls each newly shown step into view (`reveal()`).
- Photos: `src/web/src/img/photos/<name>-<width>.webp` (+ one `.jpg` fallback at the small width), inserted with the `photo(name, alt, kind, position)` macro from `src/_includes/photo.njk` (`{% from "photo.njk" import photo %}`). `card` = 600/1000 wide, cropped 4:3; `tall` = 800/1200, cropped 4:5; the Home hero is written out by hand (800/1400, 4:3). To add one: resize with Pillow (apply EXIF rotation, then save without EXIF so no GPS data ships), WebP quality ~76.
- Logos: `src/web/src/img/logos/<key>.webp`, listed in `_data/logos.json` (`companies`, `moreOrganisations`, `charities`, `press`) and shown with `logo` / `logoWall` from `_includes/logo.njk`. An entry without `logo` shows as text; to add one, save a trimmed WebP (about 400px wide) and add `logo`, `w`, `h`.
- Teachers: `_data/teachers.json` (`name`, `photo` = file in `img/teachers/`, optional `city`), shown on Locations. `npm run watch` doesn't notice brand-new `_data` files: restart it.
- `tests/Lbc.Tests` — xUnit with in-memory fakes (`Fakes.cs`); run `dotnet test`.
- Pinned versions: Microsoft.Extensions.* **10.0.x** (not 11 — must match the ASP.NET Core 10 shared framework in the Functions worker); `Microsoft.Bcl.Cryptography` is referenced directly only to lift the vulnerable version MailKit brings in; MailKit 5 (`SendAsync(new SendRequest(msg))`). Check with `dotnet list package --vulnerable --include-transitive`; Eleventy 3.1.8.

## Infrastructure (as of 2026-12-21)
**Two environments** (split 2026-12-21). The original site became **Dev** because it holds test data and sandbox settings; **Live** was created clean. Azure can't rename resources, so Dev keeps the unsuffixed names.

| | Dev | Live |
|---|---|---|
| Resource group | `rg-lbc` | `rg-lbc-live` |
| Static Web App (Free, West Europe) | `swa-lbc`, `https://kind-mud-081113903.3.azurestaticapps.net` | `swa-lbc-live`, `https://witty-wave-0619cff03.3.azurestaticapps.net` |
| Storage (Standard LRS, UK South) | `stlbc2d8cxf9r` | `stlbclivewyw9ce` |
| Deploys | every push to `main` | manual: Run workflow, target `live` (from `main` only) |
| GitHub secret | `AZURE_STATIC_WEB_APPS_API_TOKEN` | `AZURE_STATIC_WEB_APPS_API_TOKEN_LIVE` |

- **Live settings (pre-launch):** own `Jwt__SigningKey`, `ADMIN_BOOTSTRAP_KEY` and tables; `Payments__Provider=None` (Join refuses checkouts); `Smtp__*`, `Site__AdminEmail` and `Smtp__RedirectAllTo` copied from Dev, so all email still goes to the testers. No admin account or places yet.
- The site build reads `SITE_ENV` (set by the workflow): anything but `live`, including local builds, shows a red DEV banner and adds `noindex` to every page. Live also stays `noindex` until the GitHub repository **variable** `LIVE_LAUNCHED` is `true`. **On launch day:** set it, then run the Live deploy again.
- GitHub: private repo `https://github.com/atulanand1979-ai/lbc-website`, branch `main`. Workflow `.github/workflows/azure-static-web-apps.yml` tests, builds site + API itself (`skip_app_build`/`skip_api_build`) and deploys. No PR preview environments.
- Azure subscription "Azure subscription 1", **Dev** resource group **`rg-lbc`**:
  - Static Web App **`swa-lbc`** (Free, West Europe) — `https://kind-mud-081113903.3.azurestaticapps.net`. Created via CLI with **no linked repo** (portal "GitHub" source caused a repositoryUrl template error).
  - Storage account **`stlbc2d8cxf9r`** (Standard LRS, UK South).
  - SWA app settings set: `TABLES_CONNECTION_STRING`, `Jwt__SigningKey`, `ADMIN_BOOTSTRAP_KEY`, `Site__BaseUrl`, `Site__AdminEmail` (developer's gmail for now), `Smtp__*` (Gmail), `Payments__Provider=GoCardless`, `Payments__GoCardless__Environment=sandbox`, `Payments__GoCardless__AccessToken`/`WebhookSecret` (developer's own GoCardless **sandbox** account), `Payments__FakeWebhookSecret` (kept so switching back to `Fake` is one setting). Read values with `az staticwebapp appsettings list -n swa-lbc -g rg-lbc` — never commit them.
  - **Email: dedicated Gmail `classesleicesterbhangra@gmail.com`** via `smtp.gmail.com:587` StartTls with an app password (set by the developer; never handle it in chat). Gmail forces From = that address.
  - ⚠️ **`Smtp__RedirectAllTo` = developer's gmail, asm40200@gmail.com** while testing (asm40200 added 2026-12-04 at the developer's request): every system email (customer ones too, including password set-up/reset links) goes to both, subject prefixed `[to <real recipient>]`. The setting can hold several addresses separated by `,` or `;`. Set on both environments: remove from Live at go-live, keep on Dev.
  - **Dev uses the GoCardless sandbox** for testing (since 2026-12-01): Join opens GoCardless's sandbox Direct Debit page, no real money. Sandbox webhook endpoint registered at `<SWA URL>/api/payments/webhook`. The sandbox token/secret were shown in a chat session: rotate them in the sandbox dashboard. At go-live, set the client's live account on `swa-lbc-live` (`Provider=GoCardless`, `Environment=live`, live token + webhook on the real domain); Dev stays on the sandbox.
- Repo commits use the developer's personal email (set in local git config), not the work email.

## Status / next steps
0. **Live environment:** Azure resources and settings created 2026-12-21. GitHub secret `AZURE_STATIC_WEB_APPS_API_TOKEN_LIVE` added by the developer. Still to do: first Live deploy (proves the secret), bootstrap the admin, load the places (needs approval), then the go-live items below, ending with `LIVE_LAUNCHED=true`. Items 1 to 3 describe **Dev**; go-live changes in 3 to 7 apply to **Live**.
1. ✅ Deployed (site + API + Table Storage working). Admin account created (developer's gmail) via bootstrap; `ADMIN_BOOTSTRAP_KEY` can now be deleted.
2. ✅ Dev places: **all 8** (Derby, starting 2027-02-04, Leicester, Bedford, Kettering, Northampton, Nottingham, Coventry, Wolverhampton) with their weekly classes from `SeedService`. Add or change places via Admin → Places (the "Load the 8 places" button is a no-op once any place exists). Next: smoke-test PAYG (pay at class).
3. Payments: GoCardless integrated in code; Dev SWA switched to the developer's GoCardless **sandbox** (2026-12-01). Developer also has team access to the client's live GoCardless account. Sandbox done so far: Gold join + payment confirmed ✅, Bronze join + payment failed ✅. Still to test: admin cancel, mandate cancelled (scenario simulators need `mandate_activated` first). Then switch to live credentials (live-settings approval needed). Blocks go-live.
4. Email: sending from a dedicated Gmail for testing, all redirected to the developer and asm40200@gmail.com. Before go-live: decide the final mailbox (client's own or the Gmail), remove `Smtp__RedirectAllTo`, set `Site__AdminEmail` to the client's inbox. No way yet to add more admins (bootstrap only works once) — needs a script or an admin-area feature.
5. Custom domain (client currently uses leicesterbhangraclasses.co.uk) → update `Site__BaseUrl`.
6. Privacy policy, cookie notice, terms (UK GDPR); confirm VAT status.
7. Cloudflare Turnstile keys for form anti-spam — more important now PAYG bookings need no payment.

## Client update December 2026 (`08122026 UPDATE.docx`)
- **Done:** 8 cities wording; Locations A to Z with Derby "coming soon"; charity total (£110k+ on Home, £112,483.14 on Charity, counting up); membership perks and terms; Reviews "Music videos" title and text; SEN, care home and school workshop photos; Northants Telegraph link with Barchester logo on the care home card; company logos (Workshops and Book Us), 17 of 30 charity logos, news logos; Instagram reel buttons on Charity; shop prices (still "coming soon", no ordering); "Meet our teachers" on Locations (9 teachers, photos cropped from the client's poster) and two student quotes on Reviews.
- **To do:** logos for 13 charities still shown as text (Charity Link, Zinthiya, Cransley Hospice, Movember, UHCW, Falcon, Red Nose Day, Home-Start, Faces; and Apanapan, Menphess, Open Kitchen, Ramadan Food Parcel Appeal, which need identifying).
- **Waiting on the client:** "group tigers" photo for a full-width dark Home hero; the 8 city logos; each teacher's city and original photos; names and cities for the two student quotes; shop product photos.

## Copy style
- **No em dashes (—) in anything visible** (pages, page descriptions, JS messages, emails, API errors): developer's request 2026-11-22. Use a full stop, comma, colon or brackets; `-` for empty table cells. Quote front-matter `description:` values that contain `: `. Save source files as UTF-8 (the email templates once had garbled `â€”` from a bad encoding).

## Content the client must confirm
- Derby venue, day and start date (taken from the original content document) and its Instagram link; whether Bronze members may choose Derby (and start paying) before February.
- Charity total: the document gives £112,483.14, "over 110k" and "£118".
- Whether Gold also gets Super 12; whether Silver's party ticket is free and needs 6 months' membership.
- ⚠️ **Consent not yet confirmed** for the children in the SEN and school workshop photos, nor permission for the care home photo (may belong to the newspaper; only 640px wide) and the logos. They went to **Dev** on 2026-12-21 at the developer's decision while the client is asked. **Do not deploy them to Live until confirmed.** The previous photos are in git history (`fc77186`).
- "Washing Machine" taken to be The Washing Machine Project, "BNI" the business network; "Experience" and "Caterpillars Limited" corrected to Experian and Caterpillar from the client's logo sheet.
- Hike amount for Khalsa Aid (doc says "AMAN ADD THE AMOUNT HERE") — placeholder on Charity page.
- Gold copy says "advanced" but timetable says "Intermediate".
- Names tidied from the doc: "Coppa Feel"/"Copper Feel" → "CoppaFeel!", "Leicester council" → "Leicester City Council", DWP name, Coventry neonatal ward → "UHCW Neonatal Ward".
- Photos are from the client's iCloud album (chosen by Claude, 2026-11-22; SEN and Care home workshop photos added 2026-12-01). Still to confirm: a real photo of founder Aman (the Home "who we are" photo is a generic teacher shot); the Dinner and Dance photo carries a "Riks Imaging" watermark and the Music Video one has event logos (check permission); consent from people shown, especially children.
- Placeholders: shop photos, Facebook link, YouTube titles.

## Local development notes
- Run steps are in `README.md` (Azurite + `func start` + `npm run watch` + `swa start`).
- This Windows machine had **Smart App Control** blocking locally built DLLs (`0x800711C7`); the developer turned it off. `docker-compose.yml` runs Azurite + API in Linux containers as a fallback.
- The machine can run low on memory; background dev servers may be stopped by Claude Code. Docker Desktop isn't needed now.
- GitHub CLI device login timed out from the `!` shell; pushing works through Git Credential Manager instead.

## Change log
Entries before 2026-12-21 that say "live" mean the original site, which is now **Dev**.
- 2026-11-22 — First deploy confirmed. Admin bootstrapped. Fake payments enabled on live. Loaded Leicester, Bedford, Kettering (with their weekly classes) into live tables. Added working rules + `lbc` agent (`.claude/agents/lbc.md`).
- 2026-11-22 — Real email on: Gmail `classesleicesterbhangra@gmail.com` SMTP settings, new `Smtp__RedirectAllTo` option (all mail → developer while testing), `Site__AdminEmail` → developer's gmail. Deployed, then `Smtp__Mode=Smtp`; test forgot-password email arrived (in spam at first — new sender).
- 2026-11-22 — PAYG changed to "book now, pay at the class": no gateway page, confirmation email sent immediately, register shows who to collect from, duplicate bookings refused. Workflow now deploys on every push to `main` (temporary).
- 2026-11-22 — Fixed Sign out on live: the logout Set-Cookie never reached the browser when the cookie was already expired (`Cookies.Delete`, and `Max-Age=0` didn't help either — suspected Functions-host behaviour). Logout now overwrites `lbc_session` with an invalid value and no expiry; the account page checks `/api/me` afterwards and warns if still signed in.
- 2026-11-22 — Memberships via GoCardless Direct Debit: `GoCardlessPaymentGateway`, webhooks parsed as a batch, demo Direct Debit page `/dev/fake-direct-debit.html` for the fake provider, join page copy says Direct Debit. Not yet tested against the GoCardless sandbox.
- 2026-11-22 — Fixed garbled `â€”` in every email (mis-encoded em dashes in `EmailTemplates.cs`). Removed all visible em dashes from the site, emails and messages (new Copy style rule).
- 2026-11-30 — Real photos on Home (hero + who we are), Workshops (corporate, school), Charity (hike, dinner and dance) and Book Us (all 6 occasions), resized to WebP with a JPEG fallback, EXIF stripped. New `photo` macro.
- 2026-12-01 — Derby dropped: 7 cities everywhere (copy, footer, `venues.json`, `SeedService`). Footer Instagram (Leicester account), YouTube and TikTok links set; each city card on Locations links to that city's Instagram. SEN and Care home workshop photos added; header nav spacing tweaked.
- 2026-12-01 — Live payments switched from Fake to GoCardless **sandbox** (`Payments__Provider=GoCardless`, `Environment=sandbox`, sandbox token + webhook secret). Unsigned webhook POST correctly rejected (400). Local `local.settings.json` also on GoCardless sandbox.
- 2026-12-01 — Admin inbox (`Site__AdminEmail`) now gets a copy of every booking, membership and payment-problem email (no account links; password emails not copied).
- 2026-12-02 — GoCardless sandbox: Gold join and payment confirmed work end to end. GoCardless page now shows the plan and price (mandate `description`); membership/subscription name is just "<Tier> membership". Form error messages no longer hide under the sticky header (`.alert` scroll margin); duplicate-membership message mentions the email address.
- 2026-12-02 — GoCardless sandbox: Bronze join (£25) and payment failed (membership → PastDue, customer + admin emails) work. Admin emails rewritten as their own notices (clear subject, customer details, what to do) instead of copies of the customer's email.
- 2026-12-02 — Added Northampton, Nottingham, Coventry and Wolverhampton (with their weekly classes, sort order 4-7) to the live tables, so all 7 places show on Locations, Book and Join.
- 2026-12-02 — "My account" link added to the top bar (it was only in the mobile menu and footer). Account page now always shows the sign-in box, with a warning, if the sign-in check fails (was a blank page).
- 2026-12-03 — Mobile sweep: yellow top bar hidden on phones (My account, phone, email moved to the bottom of the hamburger menu; footer unchanged), slimmer sticky header, smaller type/spacing on phones, menu closes on link tap and Escape. Book a class scrolls to the next step after each choice.
- 2026-12-04 — `Smtp__RedirectAllTo` accepts a list of addresses (comma or semicolon separated).
- 2026-12-04 — Live `Smtp__RedirectAllTo` now also sends every email to asm40200@gmail.com (password links included).
- 2026-12-21 — Split into Dev (the original `swa-lbc`) and a new, clean Live (`rg-lbc-live`: `swa-lbc-live`, `stlbclivewyw9ce`) with payments off and email still redirected. Workflow: push to `main` deploys Dev, manual run with target `live` deploys Live. DEV banner and `noindex` on non-live builds.
- 2026-12-21 — Client update, first part: 8 cities with Derby (coming soon), places A to Z, charity totals that count up, new membership perks and terms, "Music videos" section on Reviews. Fixed the "Join a Class" button wrapping to a second header line on phones (now hidden there; Sign Up is in the menu) and the "Nirmal Sidhu" spelling.
- 2026-12-21 — Added Derby (Derby Moor Spencer Academy, Thursdays 7pm Beginners, from 2027-02-04) to the **Dev** tables. Live has no places yet.
- 2026-12-21 — Live is hidden from search engines (`noindex`) until the GitHub variable `LIVE_LAUNCHED` is `true`. `.azurite/` git-ignored.
- 2026-12-21 — Client update, second part: new SEN, care home and school workshop photos (consent pending, see above), company, charity and news logos, Instagram reels on Charity, care home press link, shop prices.
- 2026-12-21 — Security updates: `Microsoft.Extensions.*` 10.0.15 → 10.0.16 and `Microsoft.Bcl.Cryptography` 10.0.2 → 10.0.16. No known vulnerable packages left.
- 2026-12-21 — "Meet our teachers" section on Locations and two real student quotes on Reviews (placeholders and stars removed). Developer confirmed consent for both.
