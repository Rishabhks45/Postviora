-- =============================================================================
-- POSTVIORA SEED DATA (PostgreSQL)
-- Default initial Administrator and Application Settings
-- Admin password will be ensured by AuthService on startup if missing.
-- =============================================================================

INSERT INTO app_settings (key, value, description, updated_at) VALUES
('ScanFolderPath', 'D:\Rishabhks45\Images', 'Local folder path scanned for media assets', NOW()),
('ScanIntervalMinutes', '15', 'Interval in minutes between folder scans', NOW()),
('MetaApiVersion', 'v21.0', 'Meta Graph API version', NOW())
ON CONFLICT (key) DO NOTHING;
