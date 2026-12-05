# Temporary HTTPS access — 2026-11-23

Public URL: https://myers-activity-celebrate-appliances.trycloudflare.com
Google authorized redirect URI: https://myers-activity-celebrate-appliances.trycloudflare.com/api/auth/signin-google

The tunnel is the Docker container mechanic-shop-public-tunnel. Keep this computer and Docker running. Stop public access with:

    docker stop mechanic-shop-public-tunnel

For this tunnel configuration, start/rebuild the API with all three compose files:

    docker compose -f docker-compose.yml -f compose.local.yml -f compose.tunnel.yml up -d

The URL belongs to a temporary Cloudflare Quick Tunnel. Restarting the tunnel may assign a different URL: update compose.tunnel.yml and Google's registered redirect URI together. Google Cloud configuration must be completed by the account owner before Google sign-in works at this address. The public site and email/password access do not depend on that step.

To return to the previous local-only OAuth base URL after stopping the tunnel:

    docker compose -f docker-compose.yml -f compose.local.yml up -d --no-deps api
