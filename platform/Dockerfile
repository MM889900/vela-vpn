FROM node:24-bookworm-slim AS base
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates openssl && rm -rf /var/lib/apt/lists/*
WORKDIR /srv/vela
ENV NUXT_TELEMETRY_DISABLED=1
FROM base AS build
ARG VELA_BUILD_HEAP=1536
COPY package.json package-lock.json ./
COPY prisma ./prisma
RUN NODE_OPTIONS="--max-old-space-size=${VELA_BUILD_HEAP}" npm ci --ignore-scripts --no-audit --no-fund
COPY . .
RUN export NODE_OPTIONS="--max-old-space-size=${VELA_BUILD_HEAP}" && npm run postinstall && npm run build
FROM base AS web
COPY --from=build --chown=node:node /srv/vela/.output ./.output
USER node
ENV NODE_ENV=production HOST=0.0.0.0 PORT=3000
EXPOSE 3000
CMD ["node",".output/server/index.mjs"]
