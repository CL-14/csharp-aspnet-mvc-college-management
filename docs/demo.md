# Running the public demo

The demo uses `docker-compose.yml` plus `docker-compose.demo.yml`. The demo file adds:

- one-click sign-in on the login page and a banner saying changes reset every night
- the built-in Identity pages that register users or change passwords, emails or accounts
  are switched off (404), because every visitor shares the same demo accounts
- a database kept in memory, so restarting the container brings back fresh demo data
- a read-only container with no extra privileges, and limits on memory, CPU and processes
- a port only the server itself can reach (`127.0.0.1:8091`)
- an optional Cloudflare Tunnel container (`--profile tunnel`) that publishes the site without opening any port

## Start it

```bash
git clone https://github.com/CL-14/csharp-aspnet-mvc-college-management.git college
cd college
printf 'TUNNEL_TOKEN=%s\n' '<token from Cloudflare>' > .env   # only if you publish it, see below
chmod 600 .env
docker compose -p college-demo -f docker-compose.yml -f docker-compose.demo.yml --profile tunnel up -d --build
```

Leave out `--profile tunnel` to run it without publishing it. With Podman, use `podman compose` and the same arguments.
Check it on the server with `curl -I http://127.0.0.1:8091/Identity/Account/Login`.

## Reset it every night

Restarting the container wipes the in-memory database, and the app seeds it again on start-up.
Add one line to the crontab of the user that runs Docker (`crontab -e`):

```
5 4 * * * docker restart college-demo-web-1 >/dev/null 2>&1
```

Visitors who are signed in at that moment are signed out.

## Publish it

1. In the Cloudflare dashboard, go to Networking, then Tunnels, and create a tunnel for this demo only.
2. Copy its token into `.env` as shown above.
3. In the tunnel's Routes, add a published application (for example `college.example.com`)
   with service `http://web:8080`. The tunnel container reaches the site by that name on the
   demo's private network.
4. Add a rate-limiting rule for that hostname, so one visitor can't flood the demo.

## Update it

```bash
git pull
docker compose -p college-demo -f docker-compose.yml -f docker-compose.demo.yml --profile tunnel up -d --build
```
