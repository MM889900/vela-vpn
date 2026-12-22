-- AlterTable
ALTER TABLE `Sale` ADD COLUMN `epayId` VARCHAR(191) NULL,
    ADD COLUMN `feeFen` INTEGER NOT NULL DEFAULT 0;

-- AlterTable
ALTER TABLE `Gateway` ADD COLUMN `activePeers` INTEGER NOT NULL DEFAULT 0,
    ADD COLUMN `agentVersion` VARCHAR(191) NULL,
    ADD COLUMN `cpuPct` DOUBLE NULL,
    ADD COLUMN `diskPct` DOUBLE NULL,
    ADD COLUMN `memoryPct` DOUBLE NULL,
    ADD COLUMN `totalBytes` BIGINT UNSIGNED NOT NULL DEFAULT 0;

-- CreateTable
CREATE TABLE `Epay` (
    `id` VARCHAR(191) NOT NULL,
    `label` VARCHAR(191) NOT NULL,
    `gateway` VARCHAR(191) NOT NULL,
    `pid` VARCHAR(191) NOT NULL,
    `secret` TEXT NOT NULL,
    `kind` VARCHAR(191) NOT NULL,
    `live` BOOLEAN NOT NULL,
    `archived` BOOLEAN NOT NULL DEFAULT false,
    `bps` INTEGER NOT NULL,
    `fixedFen` INTEGER NOT NULL,
    `rank` INTEGER NOT NULL,

    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `MailServer` (
    `id` INTEGER NOT NULL DEFAULT 1,
    `host` VARCHAR(191) NOT NULL,
    `port` INTEGER NOT NULL,
    `username` VARCHAR(191) NOT NULL,
    `secret` TEXT NOT NULL,
    `sender` VARCHAR(191) NOT NULL,
    `live` BOOLEAN NOT NULL,

    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- AddForeignKey
ALTER TABLE `Sale` ADD CONSTRAINT `Sale_epayId_fkey` FOREIGN KEY (`epayId`) REFERENCES `Epay`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;
