#!/bin/sh
set -eu

# The job runs inside the private network. Its admin token expires after use.
export PGUSER=init-fiapx-dev PGSSLMODE=verify-full PGSSLROOTCERT=/etc/ssl/certs/ca-certificates.crt PGCONNECT_TIMEOUT=15
PGPASSWORD=$(wget -qO- --header="X-IDENTITY-HEADER: $IDENTITY_HEADER" \
  "$IDENTITY_ENDPOINT?api-version=2019-08-01&resource=https%3A%2F%2Fossrdbms-aad.database.windows.net" |
  sed -n 's/.*"access_token"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p')
test -n "$PGPASSWORD"
export PGPASSWORD

initialize_database() {
  psql -X -v ON_ERROR_STOP=1 -d "$1" -v login="$2" <<'SQL'
\getenv password APP_PASSWORD
BEGIN;
SELECT format('CREATE ROLE %I LOGIN', :'login')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = :'login') \gexec
ALTER ROLE :"login" PASSWORD :'password';
GRANT CONNECT ON DATABASE :"DBNAME" TO CURRENT_USER;
REVOKE CONNECT ON DATABASE :"DBNAME" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"DBNAME" TO :"login";
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE, CREATE ON SCHEMA public TO :"login";
COMMIT;
SQL
}

export APP_PASSWORD="$AUTH_PASSWORD"
initialize_database auth_db fiap_auth
export APP_PASSWORD="$VIDEO_PASSWORD"
initialize_database fiap_videos fiap_videos
