CREATE TABLE resil_item_accounts (
  user_id text PRIMARY KEY REFERENCES "User"(id) ON DELETE CASCADE,
  steam_id text UNIQUE CHECK (steam_id ~ '^[0-9]{17}$'),
  challenge_hash text UNIQUE,
  expires_at timestamptz,
  CHECK ((challenge_hash IS NULL) = (expires_at IS NULL)),
  CHECK (steam_id IS NULL OR challenge_hash IS NULL)
);
--> statement-breakpoint
CREATE TABLE resil_item_phone_offers (
  user_id text NOT NULL REFERENCES "User"(id) ON DELETE CASCADE,
  kind text NOT NULL CHECK (kind IN ('desk','mobile')),
  numbers integer[] NOT NULL,
  expires_at timestamptz NOT NULL,
  PRIMARY KEY (user_id,kind)
);
--> statement-breakpoint
CREATE TABLE resil_item_phones (
  user_id text NOT NULL REFERENCES "User"(id) ON DELETE CASCADE,
  kind text NOT NULL CHECK (kind IN ('desk','mobile')),
  number integer NOT NULL UNIQUE CHECK (number BETWEEN 1 AND 99990000),
  listing text CHECK (length(listing) BETWEEN 1 AND 64),
  PRIMARY KEY (user_id,kind)
);
--> statement-breakpoint
CREATE TABLE resil_item_device_issues (
  user_id text NOT NULL REFERENCES "User"(id) ON DELETE CASCADE,
  server_id text NOT NULL,
  wipe text NOT NULL,
  kind text NOT NULL CHECK (kind IN ('desk','mobile')),
  issued_at timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY(user_id, server_id, wipe, kind)
);
--> statement-breakpoint
CREATE TABLE resil_item_keys (
  code integer PRIMARY KEY CHECK(code BETWEEN 1 AND 99999),
  user_id text NOT NULL REFERENCES "User"(id) ON DELETE CASCADE,
  label text NOT NULL CHECK(length(label) BETWEEN 1 AND 64)
);
--> statement-breakpoint
CREATE INDEX resil_item_keys_owner ON resil_item_keys(user_id);
--> statement-breakpoint
CREATE TABLE resil_item_media (
 id uuid PRIMARY KEY, user_id text NOT NULL REFERENCES "User"(id) ON DELETE CASCADE,
 kind text NOT NULL CHECK(kind IN ('photo','tape')), title text NOT NULL CHECK(length(title) BETWEEN 1 AND 80),
 bytes bytea NOT NULL CHECK(octet_length(bytes) BETWEEN 1 AND 1500000),
 seconds integer CHECK(seconds IN (10,20,30)), share_id uuid UNIQUE,
 creator_steam text, created_at timestamptz NOT NULL DEFAULT now(),
 CHECK ((kind='tape')=(seconds IS NOT NULL)), CHECK (share_id IS NULL OR kind='photo')
);
--> statement-breakpoint
CREATE INDEX resil_item_media_owner ON resil_item_media(user_id,created_at);
--> statement-breakpoint
CREATE TABLE resil_item_collections (
 id uuid PRIMARY KEY, owner_id text NOT NULL REFERENCES "User"(id) ON DELETE CASCADE, name text NOT NULL,
 entries jsonb NOT NULL CHECK(jsonb_typeof(entries)='array' AND jsonb_array_length(entries) BETWEEN 1 AND 32),
 created_at timestamptz NOT NULL DEFAULT now()
);
--> statement-breakpoint
CREATE TABLE resil_item_admin_audit (
 id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY, actor text NOT NULL, action text NOT NULL,
 details jsonb NOT NULL, created_at timestamptz NOT NULL DEFAULT now()
);
--> statement-breakpoint
ALTER TABLE resil_item_accounts ADD COLUMN photo_root text REFERENCES "Folder"(id) ON DELETE SET NULL;
--> statement-breakpoint
ALTER TABLE resil_item_media ADD COLUMN folder_id text REFERENCES "Folder"(id) ON DELETE SET NULL;
--> statement-breakpoint
ALTER TABLE resil_item_device_issues ADD COLUMN issue_id uuid NOT NULL UNIQUE DEFAULT gen_random_uuid(), ADD COLUMN delivered_at timestamptz;
--> statement-breakpoint
ALTER TABLE resil_item_phones ADD COLUMN token uuid UNIQUE NOT NULL DEFAULT gen_random_uuid(), ADD COLUMN last_announcement timestamptz;
--> statement-breakpoint
CREATE TABLE resil_item_number_rules (pattern text PRIMARY KEY CHECK(pattern ~ '^[0-9X]{8}$'));
--> statement-breakpoint
CREATE TABLE resil_item_collection_media (
 collection_id uuid NOT NULL REFERENCES resil_item_collections(id) ON DELETE CASCADE,
 media_id uuid NOT NULL REFERENCES resil_item_media(id) DEFERRABLE INITIALLY DEFERRED,
 PRIMARY KEY(collection_id,media_id)
);
