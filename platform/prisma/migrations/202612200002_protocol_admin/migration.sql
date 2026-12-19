ALTER TABLE `Gateway` ADD COLUMN `protocolPolicy` TEXT NULL, ADD COLUMN `protocolReport` TEXT NULL, ADD COLUMN `protocolTotals` TEXT NULL;
ALTER TABLE `GatewayInvite` ADD COLUMN `protocolPolicy` TEXT NULL;
