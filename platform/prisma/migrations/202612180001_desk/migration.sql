-- AlterTable
ALTER TABLE `Member` MODIFY `role` ENUM('MEMBER', 'ADMIN', 'SUPPORT') NOT NULL DEFAULT 'MEMBER';

-- AlterTable
ALTER TABLE `Device` ADD COLUMN `paused` BOOLEAN NOT NULL DEFAULT false;

-- AlterTable
ALTER TABLE `Gateway` ADD COLUMN `cores` INTEGER NULL,
    ADD COLUMN `load1` DOUBLE NULL;

-- AlterTable
ALTER TABLE `Settings` ADD COLUMN `logo` VARCHAR(191) NOT NULL DEFAULT '';

-- CreateTable
CREATE TABLE `Ticket` (
    `id` VARCHAR(191) NOT NULL,
    `memberId` VARCHAR(191) NOT NULL,
    `text` TEXT NOT NULL,
    `reply` TEXT NULL,
    `created` DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    `answered` DATETIME(3) NULL,

    INDEX `Ticket_memberId_created_idx`(`memberId`, `created`),
    INDEX `Ticket_answered_created_idx`(`answered`, `created`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;

-- AddForeignKey
ALTER TABLE `Ticket` ADD CONSTRAINT `Ticket_memberId_fkey` FOREIGN KEY (`memberId`) REFERENCES `Member`(`id`) ON DELETE CASCADE ON UPDATE CASCADE;
