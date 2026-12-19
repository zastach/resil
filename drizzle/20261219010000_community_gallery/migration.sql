CREATE TABLE resil_gallery (
 folder text PRIMARY KEY REFERENCES "Folder"(id) ON DELETE CASCADE,
 listed boolean NOT NULL DEFAULT false,
 category text NOT NULL DEFAULT 'Other',
 reuse boolean NOT NULL DEFAULT false,
 cover text REFERENCES "File"(id) ON DELETE SET NULL
);
--> statement-breakpoint
CREATE TABLE resil_stars (
 member text REFERENCES "User"(id) ON DELETE CASCADE,
 image text REFERENCES "File"(id) ON DELETE CASCADE,
 PRIMARY KEY(member,image)
);
--> statement-breakpoint
CREATE INDEX resil_stars_image ON resil_stars(image);
--> statement-breakpoint
CREATE TABLE resil_reports (
 member text REFERENCES "User"(id) ON DELETE CASCADE,
 image text REFERENCES "File"(id) ON DELETE CASCADE,
 reason text NOT NULL,
 PRIMARY KEY(member,image)
);
--> statement-breakpoint
CREATE INDEX resil_reports_image ON resil_reports(image);
--> statement-breakpoint
CREATE TABLE resil_hidden (
 image text PRIMARY KEY REFERENCES "File"(id) ON DELETE CASCADE
);
--> statement-breakpoint
CREATE FUNCTION resil_unlist() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
 UPDATE resil_gallery SET listed=false, reuse=false WHERE folder=NEW.id;
 RETURN NEW;
END $$;
--> statement-breakpoint
CREATE TRIGGER resil_folder_private AFTER UPDATE OF public ON "Folder"
 FOR EACH ROW WHEN (NOT NEW.public) EXECUTE FUNCTION resil_unlist();
