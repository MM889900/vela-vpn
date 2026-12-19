-- Backward-compatible metadata only. Never rename, delete or rotate existing devices.
ALTER TABLE `Device`
  ADD COLUMN `label` VARCHAR(40) NULL,
  ADD COLUMN `platform` VARCHAR(16) NULL,
  ADD COLUMN `model` VARCHAR(100) NULL,
  ADD COLUMN `clientVersion` VARCHAR(40) NULL,
  ADD COLUMN `lastClientAt` DATETIME(3) NULL;