#!/usr/bin/env bash
set -euo pipefail

base_url=${1%/}
home=$(mktemp)
trap 'rm -f "$home"' EXIT

check_page() {
  local status
  status=$(curl -fsS --max-time 10 -o "$2" -w '%{http_code}' "$base_url$1") || return 1
  if [[ $status != 200 ]]; then
    echo "$1 returned HTTP $status" >&2
    return 1
  fi
}

# The web service has no health check and runs migrations on startup.
until check_page / "$home"; do
  if (( SECONDS >= 120 )); then
    echo "Timed out waiting for $base_url/" >&2
    exit 1
  fi
  sleep 2
done
check_page /News /dev/null
check_page /Live /dev/null
# Loaded only by the admin statistics page, which needs a signed-in user.
check_page /chart.js/Chart.min.js /dev/null

grep -oE "(href|src)=[\"']/(css|js|lib|img|images)/[^\"']+" "$home" |
  sed -E "s/^(href|src)=[\"']//;s/\&amp;/\&/g" |
  sort -u |
  while IFS= read -r path; do
    echo "Checking $path"
    curl -fsS -o /dev/null "$base_url$path"
  done
