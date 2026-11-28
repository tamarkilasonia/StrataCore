#!/usr/bin/env bash
# Runs StrataCore.Web locally and sets up the default tenant with the StrataCore recipe on first run.
# Development only: the admin password comes from STRATA_ADMIN_PASSWORD (default 'Password1!').
# Reset the site with: rm -rf src/StrataCore/StrataCore.Web/App_Data
set -euo pipefail
cd "$(dirname "$0")/../StrataCore.Web"

export ASPNETCORE_ENVIRONMENT=Development
export OrchardCore__AutoSetup__AutoSetupPath=""
export OrchardCore__AutoSetup__Tenants__0__ShellName=Default
export OrchardCore__AutoSetup__Tenants__0__SiteName=StrataCore
export OrchardCore__AutoSetup__Tenants__0__SiteTimeZone=Europe/London
export OrchardCore__AutoSetup__Tenants__0__AdminUsername=admin
export OrchardCore__AutoSetup__Tenants__0__AdminEmail=admin@example.com
export OrchardCore__AutoSetup__Tenants__0__AdminPassword="${STRATA_ADMIN_PASSWORD:-Password1!}"
export OrchardCore__AutoSetup__Tenants__0__DatabaseProvider=Sqlite
export OrchardCore__AutoSetup__Tenants__0__RecipeName=StrataCore

exec dotnet run --no-build -f net11.0 --no-launch-profile --urls "${STRATA_URL:-http://localhost:5100}"
