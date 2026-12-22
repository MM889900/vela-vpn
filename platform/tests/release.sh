#!/usr/bin/env bash
# Run only on a dedicated build host with an EMPTY loopback test DB.
set -euo pipefail
cd "$(dirname "$0")/.."
node -e 'const u=new URL(process.env.DATABASE_URL);if(!["localhost","127.0.0.1"].includes(u.hostname)||!/^\/check_[a-zA-Z0-9_]+$/.test(u.pathname))throw Error("local check_ DB only")'
[[ ! -e .env ]] || { echo 'Use a clean test checkout without .env'; exit 1; }
export MASTER_KEY=$(openssl rand -hex 32)
export ADMIN_PASSWORD=$(openssl rand -hex 20)
export ADMIN_EMAIL=qa-admin@example.test
export SITE_URL=http://127.0.0.1:3019
dir=$(mktemp -d)
trap 'rm -rf -- "$dir"' EXIT
export VELA_TEST_CERT=$dir/cert
openssl req -x509 -newkey rsa:2048 -nodes -keyout "$VELA_TEST_CERT.key" -out "$VELA_TEST_CERT" -days 1 -subj /CN=smtp.vela.test -addext subjectAltName=DNS:smtp.vela.test 2>/dev/null
for script in lite.sh node/setup.sh backup.sh upgrade-lite.sh; do bash -n "$script"; done
python3 -B tests/agent_test.py
npm run check
npm run build
npm run migrate
node_modules/.bin/prisma migrate diff --from-url "$DATABASE_URL" --to-schema-datamodel prisma/schema.prisma --exit-code
npm run seed
npm test
node tests/enrollment.mjs
