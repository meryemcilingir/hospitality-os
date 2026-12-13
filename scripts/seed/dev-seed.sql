-- HospitalityOS local development / E2E seed (task 0.12a, hotel structure since task 1.1). NOT for production.
--
-- Tenant "Aurora Hotels" with two properties:
--   Aurora Boutique Hotel  the template hotel (data-and-persistence.md §7, fictional): Europe/Istanbul, EUR, 3 floors,
--                          42 rooms, 5 room types — STD ×14, TWN ×8, DLX ×10, FAM ×6, STE ×4
--   Aurora Bodrum          a second property with settings only (no rooms), for the property picker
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
  ('0193c000-0000-7000-8000-000000000011', '0193c000-0000-7000-8000-000000000001', 'Aurora Boutique Hotel', 'Active', now()),
  ('0193c000-0000-7000-8000-000000000012', '0193c000-0000-7000-8000-000000000001', 'Aurora Bodrum', 'Active', now())
ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name;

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

-- ---------------------------------------------------------------------------------------------------------------------
-- PropertySetup (task 1.1): settings of both properties; floors, room types and rooms of Aurora Boutique Hotel.
-- Seeded rows publish no events; the Reservations inventory of these room types is seeded below (task 1.3).
-- ---------------------------------------------------------------------------------------------------------------------
INSERT INTO property.property_settings (property_id, tenant_id, time_zone_id, currency, check_in_time, check_out_time,
                                        default_language, languages, inspection_required, room_charge_allowed,
                                        created_at, updated_at, reversal_limit_amount, reversal_limit_currency)
VALUES
  ('0193c000-0000-7000-8000-000000000011', '0193c000-0000-7000-8000-000000000001', 'Europe/Istanbul', 'EUR', '14:00', '12:00',
   'en', ARRAY['en', 'tr', 'de', 'ru', 'ar'], true, true, now(), now(), 250, 'EUR'),
  ('0193c000-0000-7000-8000-000000000012', '0193c000-0000-7000-8000-000000000001', 'Europe/Istanbul', 'EUR', '14:00', '11:00',
   'tr', ARRAY['tr', 'en'], false, true, now(), now(), 150, 'EUR')
ON CONFLICT (property_id) DO NOTHING;

INSERT INTO property.floors (id, tenant_id, property_id, number, name, created_at, updated_at)
SELECT ('0193c000-0000-7000-8000-00000000040' || f)::uuid, '0193c000-0000-7000-8000-000000000001',
       '0193c000-0000-7000-8000-000000000011', f, name, now(), now()
FROM (VALUES (1, 'First floor'), (2, 'Second floor'), (3, 'Third floor')) AS floors(f, name)
ON CONFLICT (id) DO NOTHING;

INSERT INTO property.room_types (id, tenant_id, property_id, code, name, base_occupancy, max_occupancy, description,
                                 amenities, created_at, updated_at)
VALUES
  ('0193c000-0000-7000-8000-000000000501', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000011',
   'STD', 'Standard Double', 2, 2, 'Queen bed, city view, 20 m².', ARRAY['Wi-Fi', 'Air conditioning', 'Safe'], now(), now()),
  ('0193c000-0000-7000-8000-000000000502', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000011',
   'TWN', 'Standard Twin', 2, 2, 'Two single beds, courtyard view, 20 m².', ARRAY['Wi-Fi', 'Air conditioning', 'Safe'], now(), now()),
  ('0193c000-0000-7000-8000-000000000503', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000011',
   'DLX', 'Deluxe Double', 2, 3, 'King bed, Bosphorus glimpse, 28 m², sofa bed.', ARRAY['Wi-Fi', 'Air conditioning', 'Safe', 'Minibar', 'Bathtub'], now(), now()),
  ('0193c000-0000-7000-8000-000000000504', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000011',
   'FAM', 'Family Room', 2, 4, 'Double bed and bunk beds, 32 m².', ARRAY['Wi-Fi', 'Air conditioning', 'Safe', 'Minibar'], now(), now()),
  ('0193c000-0000-7000-8000-000000000505', '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000011',
   'STE', 'Junior Suite', 2, 3, 'Separate living area, terrace, 45 m².', ARRAY['Wi-Fi', 'Air conditioning', 'Safe', 'Minibar', 'Bathtub', 'Terrace', 'Espresso machine'], now(), now())
ON CONFLICT (id) DO NOTHING;

-- 42 rooms, 14 per floor (x01–x14). Id = …-8001-<room number>; the static QR code is fixed for local use only.
INSERT INTO property.rooms (id, tenant_id, property_id, number, floor_id, room_type_id, features, static_qr_code, is_active,
                            created_at, updated_at)
SELECT ('0193c000-0000-7000-8001-' || lpad(number::text, 12, '0'))::uuid,
       '0193c000-0000-7000-8000-000000000001', '0193c000-0000-7000-8000-000000000011',
       number::text,
       ('0193c000-0000-7000-8000-00000000040' || number / 100)::uuid,
       ('0193c000-0000-7000-8000-00000000050' || type_no)::uuid,
       features, left(md5('aurora-room-' || number), 22), true, now(), now()
FROM (
  SELECT number,
         CASE
           WHEN number BETWEEN 101 AND 108 OR number BETWEEN 201 AND 206 THEN 1   -- STD ×14
           WHEN number BETWEEN 109 AND 114 OR number BETWEEN 207 AND 208 THEN 2   -- TWN ×8
           WHEN number BETWEEN 209 AND 214 OR number BETWEEN 301 AND 304 THEN 3   -- DLX ×10
           WHEN number BETWEEN 305 AND 310 THEN 4                                 -- FAM ×6
           ELSE 5                                                                 -- STE ×4 (311–314)
         END AS type_no,
         CASE WHEN number % 100 IN (1, 14) THEN ARRAY['Corner room'] ELSE ARRAY[]::text[] END AS features
  FROM (SELECT f * 100 + r AS number FROM generate_series(1, 3) AS f, generate_series(1, 14) AS r) AS numbers
) AS rooms
ON CONFLICT (id) DO NOTHING;

COMMIT;
