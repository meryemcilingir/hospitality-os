-- HospitalityOS local development / E2E seed (task 0.12a). NOT for production; the template hotel "Aurora" with rooms,
-- rates and the demo users arrives with task 1.1 and replaces this file.
--
-- Idempotent (fixed ids, upserts): run it as often as you like with scripts/seed-dev.sh or scripts/seed-dev.ps1.
-- Runs as the application role hos_app with app.tenant_id set, the same path the API uses, so RLS WITH CHECK applies.
--
-- Users (password for both: Aurora-Demo-2026!  — local only, ASP.NET Core Identity V3 hash with a fixed salt):
--   reception@aurora.test  Receptionist (REC) at both properties  → has to pick a property after login
--   owner@aurora.test      Owner (OW) at organisation level       → may work at tenant level or pick a property
\set ON_ERROR_STOP on

BEGIN;

INSERT INTO identity.users (id, email, normalized_email, display_name, locale, status, password_hash,
                            failed_login_count, lockout_ends_at, is_platform_admin, created_at, last_login_at)
VALUES
  ('0193c000-0000-7000-8000-000000000101', 'reception@aurora.test', 'RECEPTION@AURORA.TEST', 'Ada Reception', 'en',
   'Active', 'AQAAAAIAAYagAAAAEF7tCis8TV5vcIGSo7TF1udoQYxh7ArA+JgwH9tJLuLVVLBzJ2fMx8yGyH44eObsUA==', 0, NULL, false, now(), NULL),
  ('0193c000-0000-7000-8000-000000000102', 'owner@aurora.test', 'OWNER@AURORA.TEST', 'Oğuz Owner', 'tr',
   'Active', 'AQAAAAIAAYagAAAAEF7tCis8TV5vcIGSo7TF1udoQYxh7ArA+JgwH9tJLuLVVLBzJ2fMx8yGyH44eObsUA==', 0, NULL, false, now(), NULL)
ON CONFLICT (id) DO UPDATE
  SET password_hash = EXCLUDED.password_hash, status = 'Active', failed_login_count = 0, lockout_ends_at = NULL;

SET LOCAL app.tenant_id = '0193c000-0000-7000-8000-000000000001';

INSERT INTO platform.tenants (id, name, status, is_demo, created_at)
VALUES ('0193c000-0000-7000-8000-000000000001', 'Aurora Hotels', 'Active', false, now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO platform.properties (id, tenant_id, name, status, created_at)
VALUES
  ('0193c000-0000-7000-8000-000000000011', '0193c000-0000-7000-8000-000000000001', 'Aurora Istanbul', 'Active', now()),
  ('0193c000-0000-7000-8000-000000000012', '0193c000-0000-7000-8000-000000000001', 'Aurora Bodrum', 'Active', now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO identity.memberships (id, tenant_id, user_id, status, created_at)
VALUES
  ('0193c000-0000-7000-8000-000000000201', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000101', 'Active', now()),
  ('0193c000-0000-7000-8000-000000000202', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000102', 'Active', now())
ON CONFLICT (id) DO NOTHING;

INSERT INTO identity.role_assignments (id, tenant_id, user_id, role_code, scope_type, scope_id, created_at)
VALUES
  ('0193c000-0000-7000-8000-000000000301', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000101',
   'REC', 'Property', '0193c000-0000-7000-8000-000000000011', now()),
  ('0193c000-0000-7000-8000-000000000302', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000101',
   'REC', 'Property', '0193c000-0000-7000-8000-000000000012', now()),
  ('0193c000-0000-7000-8000-000000000303', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000102',
   'OW', 'Organization', '0193c000-0000-7000-8000-000000000001', now())
ON CONFLICT (id) DO NOTHING;

COMMIT;
