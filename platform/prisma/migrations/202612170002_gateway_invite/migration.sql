CREATE TABLE `GatewayInvite` (
    `id` VARCHAR(191) NOT NULL,
    `name` VARCHAR(191) NOT NULL,
    `host` VARCHAR(191) NOT NULL,
    `port` INTEGER NOT NULL,
    `tier` INTEGER NOT NULL,
    `codeHash` CHAR(64) NOT NULL,
    `expiresAt` DATETIME(3) NOT NULL,
    UNIQUE INDEX `GatewayInvite_codeHash_key`(`codeHash`),
    INDEX `GatewayInvite_expiresAt_idx`(`expiresAt`),
    UNIQUE INDEX `GatewayInvite_host_port_key`(`host`, `port`),
    PRIMARY KEY (`id`)
) DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
