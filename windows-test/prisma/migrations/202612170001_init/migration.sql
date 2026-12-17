-- CreateTable
CREATE TABLE `Member` (
    `id` VARCHAR(191) NOT NULL,
    `email` VARCHAR(191) NOT NULL,
    `digest` VARCHAR(191) NOT NULL,
    `role` ENUM('MEMBER', 'ADMIN') NOT NULL DEFAULT 'MEMBER',
    `verified` DATETIME(3) NULL,
    `banned` BOOLEAN NOT NULL DEFAULT false,
    `inviteCode` VARCHAR(191) NOT NULL,
    `sponsorId` VARCHAR(191) NULL,
    `joined` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),

    UNIQUE INDEX `Member_email_key`(`email`),
    UNIQUE INDEX `Member_inviteCode_key`(`inviteCode`),
    INDEX `Member_sponsorId_joined_idx`(`sponsorId`, `joined`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Login` (
    `id` VARCHAR(191) NOT NULL,
    `memberId` VARCHAR(191) NOT NULL,
    `refreshHash` VARCHAR(191) NOT NULL,
    `until` DATETIME(3) NOT NULL,
    `revoked` BOOLEAN NOT NULL DEFAULT false,

    UNIQUE INDEX `Login_refreshHash_key`(`refreshHash`),
    INDEX `Login_memberId_revoked_idx`(`memberId`, `revoked`),
    INDEX `Login_until_idx`(`until`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `MailLink` (
    `hash` CHAR(64) NOT NULL,
    `memberId` VARCHAR(191) NOT NULL,
    `purpose` ENUM('VERIFY', 'RESET') NOT NULL,
    `until` DATETIME(3) NOT NULL,

    INDEX `MailLink_memberId_purpose_idx`(`memberId`, `purpose`),
    INDEX `MailLink_until_idx`(`until`),
    PRIMARY KEY (`hash`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Throttle` (
    `bucket` VARCHAR(191) NOT NULL,
    `hits` INTEGER NOT NULL,
    `until` DATETIME(3) NOT NULL,

    INDEX `Throttle_until_idx`(`until`),
    PRIMARY KEY (`bucket`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Plan` (
    `id` VARCHAR(191) NOT NULL,
    `title` VARCHAR(191) NOT NULL,
    `summary` VARCHAR(191) NOT NULL,
    `monthly` INTEGER UNSIGNED NOT NULL,
    `quarterly` INTEGER UNSIGNED NOT NULL,
    `yearly` INTEGER UNSIGNED NOT NULL,
    `gib` INTEGER UNSIGNED NOT NULL,
    `slots` SMALLINT UNSIGNED NOT NULL,
    `tier` SMALLINT UNSIGNED NOT NULL,
    `live` BOOLEAN NOT NULL DEFAULT true,
    `archived` BOOLEAN NOT NULL DEFAULT false,
    `created` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),

    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Sale` (
    `id` VARCHAR(191) NOT NULL,
    `memberId` VARCHAR(191) NOT NULL,
    `planId` VARCHAR(191) NOT NULL,
    `requestId` VARCHAR(191) NOT NULL,
    `title` VARCHAR(191) NOT NULL,
    `months` INTEGER NOT NULL,
    `totalFen` INTEGER UNSIGNED NOT NULL,
    `quota` BIGINT UNSIGNED NOT NULL,
    `slots` INTEGER NOT NULL,
    `tier` INTEGER NOT NULL,
    `sponsorId` VARCHAR(191) NULL,
    `rateBps` INTEGER NOT NULL DEFAULT 3000,
    `channel` ENUM('USDT', 'ALIPAY', 'WECHAT') NOT NULL,
    `usdFen` INTEGER NOT NULL,
    `quoteCents` INTEGER NOT NULL,
    `state` ENUM('PENDING', 'PAID', 'CANCELLED', 'EXPIRED', 'REVIEW', 'REFUNDED') NOT NULL DEFAULT 'PENDING',
    `remoteId` VARCHAR(191) NULL,
    `payUrl` TEXT NULL,
    `cryptoAmount` DECIMAL(26, 8) NULL,
    `created` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    `deadline` DATETIME(3) NOT NULL,
    `settled` DATETIME(3) NULL,

    UNIQUE INDEX `Sale_remoteId_key`(`remoteId`),
    INDEX `Sale_memberId_created_idx`(`memberId`, `created`),
    INDEX `Sale_state_deadline_idx`(`state`, `deadline`),
    UNIQUE INDEX `Sale_memberId_requestId_key`(`memberId`, `requestId`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Receipt` (
    `saleId` VARCHAR(191) NOT NULL,
    `transactionId` VARCHAR(191) NOT NULL,
    `eventId` VARCHAR(191) NOT NULL,
    `at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),

    UNIQUE INDEX `Receipt_transactionId_key`(`transactionId`),
    UNIQUE INDEX `Receipt_eventId_key`(`eventId`),
    PRIMARY KEY (`saleId`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Reward` (
    `saleId` VARCHAR(191) NOT NULL,
    `ownerId` VARCHAR(191) NOT NULL,
    `fen` INTEGER UNSIGNED NOT NULL,
    `availableAt` DATETIME(3) NOT NULL,
    `reversed` BOOLEAN NOT NULL DEFAULT false,

    INDEX `Reward_ownerId_reversed_availableAt_idx`(`ownerId`, `reversed`, `availableAt`),
    PRIMARY KEY (`saleId`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Payout` (
    `id` VARCHAR(191) NOT NULL,
    `memberId` VARCHAR(191) NOT NULL,
    `requestId` VARCHAR(191) NOT NULL,
    `fen` INTEGER UNSIGNED NOT NULL,
    `account` TEXT NOT NULL,
    `state` ENUM('REQUESTED', 'APPROVED', 'PAID', 'REJECTED') NOT NULL DEFAULT 'REQUESTED',
    `reference` VARCHAR(191) NULL,
    `note` VARCHAR(191) NULL,
    `created` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    `updated` DATETIME(3) NOT NULL,

    UNIQUE INDEX `Payout_reference_key`(`reference`),
    INDEX `Payout_memberId_state_idx`(`memberId`, `state`),
    UNIQUE INDEX `Payout_memberId_requestId_key`(`memberId`, `requestId`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Access` (
    `memberId` VARCHAR(191) NOT NULL,
    `title` VARCHAR(191) NOT NULL,
    `until` DATETIME(3) NOT NULL,
    `quota` BIGINT UNSIGNED NOT NULL,
    `used` BIGINT UNSIGNED NOT NULL DEFAULT 0,
    `tier` INTEGER NOT NULL,
    `slots` INTEGER NOT NULL,
    `suspended` BOOLEAN NOT NULL DEFAULT false,

    INDEX `Access_until_idx`(`until`),
    PRIMARY KEY (`memberId`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Device` (
    `id` INTEGER NOT NULL AUTO_INCREMENT,
    `memberId` VARCHAR(191) NOT NULL,
    `name` VARCHAR(191) NOT NULL,
    `nonce` VARCHAR(191) NOT NULL,
    `publicKey` VARCHAR(64) NOT NULL,
    `tokenHash` CHAR(64) NOT NULL,
    `seen` DATETIME(3) NULL,
    `created` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),

    UNIQUE INDEX `Device_publicKey_key`(`publicKey`),
    UNIQUE INDEX `Device_tokenHash_key`(`tokenHash`),
    INDEX `Device_memberId_idx`(`memberId`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Gateway` (
    `id` VARCHAR(191) NOT NULL,
    `name` VARCHAR(191) NOT NULL,
    `host` VARCHAR(191) NOT NULL,
    `port` INTEGER NOT NULL,
    `publicKey` VARCHAR(64) NOT NULL,
    `secretHash` CHAR(64) NOT NULL,
    `tier` INTEGER NOT NULL,
    `live` BOOLEAN NOT NULL DEFAULT false,
    `seen` DATETIME(3) NULL,

    UNIQUE INDEX `Gateway_publicKey_key`(`publicKey`),
    UNIQUE INDEX `Gateway_secretHash_key`(`secretHash`),
    UNIQUE INDEX `Gateway_host_port_key`(`host`, `port`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Report` (
    `gatewayId` VARCHAR(191) NOT NULL,
    `batch` VARCHAR(191) NOT NULL,
    `created` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),

    INDEX `Report_created_idx`(`created`),
    PRIMARY KEY (`gatewayId`, `batch`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Settings` (
    `id` INTEGER NOT NULL DEFAULT 1,
    `brand` VARCHAR(191) NOT NULL DEFAULT '帆行 Vela',
    `support` VARCHAR(191) NOT NULL DEFAULT '',
    `banner` VARCHAR(191) NOT NULL DEFAULT '',
    `usdt` BOOLEAN NOT NULL DEFAULT false,
    `alipay` BOOLEAN NOT NULL DEFAULT false,
    `wechat` BOOLEAN NOT NULL DEFAULT false,
    `usdFen` INTEGER NOT NULL DEFAULT 720,

    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- CreateTable
CREATE TABLE `Audit` (
    `id` VARCHAR(191) NOT NULL,
    `actorId` VARCHAR(191) NULL,
    `action` VARCHAR(191) NOT NULL,
    `target` VARCHAR(191) NOT NULL,
    `at` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),

    INDEX `Audit_at_idx`(`at`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- AddForeignKey
ALTER TABLE `Member` ADD CONSTRAINT `Member_sponsorId_fkey` FOREIGN KEY (`sponsorId`) REFERENCES `Member`(`id`) ON DELETE RESTRICT ON UPDATE RESTRICT;

-- AddForeignKey
ALTER TABLE `Login` ADD CONSTRAINT `Login_memberId_fkey` FOREIGN KEY (`memberId`) REFERENCES `Member`(`id`) ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `MailLink` ADD CONSTRAINT `MailLink_memberId_fkey` FOREIGN KEY (`memberId`) REFERENCES `Member`(`id`) ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Sale` ADD CONSTRAINT `Sale_memberId_fkey` FOREIGN KEY (`memberId`) REFERENCES `Member`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Sale` ADD CONSTRAINT `Sale_planId_fkey` FOREIGN KEY (`planId`) REFERENCES `Plan`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Sale` ADD CONSTRAINT `Sale_sponsorId_fkey` FOREIGN KEY (`sponsorId`) REFERENCES `Member`(`id`) ON DELETE RESTRICT ON UPDATE RESTRICT;

-- AddForeignKey
ALTER TABLE `Receipt` ADD CONSTRAINT `Receipt_saleId_fkey` FOREIGN KEY (`saleId`) REFERENCES `Sale`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Reward` ADD CONSTRAINT `Reward_saleId_fkey` FOREIGN KEY (`saleId`) REFERENCES `Sale`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Reward` ADD CONSTRAINT `Reward_ownerId_fkey` FOREIGN KEY (`ownerId`) REFERENCES `Member`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Payout` ADD CONSTRAINT `Payout_memberId_fkey` FOREIGN KEY (`memberId`) REFERENCES `Member`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Access` ADD CONSTRAINT `Access_memberId_fkey` FOREIGN KEY (`memberId`) REFERENCES `Member`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Device` ADD CONSTRAINT `Device_memberId_fkey` FOREIGN KEY (`memberId`) REFERENCES `Access`(`memberId`) ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Report` ADD CONSTRAINT `Report_gatewayId_fkey` FOREIGN KEY (`gatewayId`) REFERENCES `Gateway`(`id`) ON DELETE CASCADE ON UPDATE CASCADE;

-- AddForeignKey
ALTER TABLE `Audit` ADD CONSTRAINT `Audit_actorId_fkey` FOREIGN KEY (`actorId`) REFERENCES `Member`(`id`) ON DELETE RESTRICT ON UPDATE CASCADE;

ALTER TABLE Member ADD CHECK (sponsorId IS NULL OR id <> sponsorId);
ALTER TABLE Sale ADD CHECK (rateBps = 3000 AND months IN (1,3,12) AND totalFen>0 AND slots>0 AND quota>0);
ALTER TABLE Plan ADD CHECK (monthly>0 AND quarterly>0 AND yearly>0 AND slots>0 AND gib>0);
ALTER TABLE Payout ADD CHECK (fen>0 AND (state <> 'PAID' OR reference IS NOT NULL));
ALTER TABLE Reward ADD CHECK (fen>0);
ALTER TABLE Gateway ADD CHECK (port BETWEEN 1 AND 65535);
ALTER TABLE Access ADD CHECK (slots>0 AND quota>0);
ALTER TABLE Settings ADD CHECK (id=1 AND usdFen>0);
