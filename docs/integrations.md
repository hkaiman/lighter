# Lighter local API and integrations

The local API is **disabled by default** and binds **only to `127.0.0.1`** (loopback). It never
listens on LAN interfaces. Enable it in **Settings → Integration → Local REST API**, choose a
port (default `47820`), and generate a token.

Every request must include the token:

```http
Authorization: Bearer <token>
```

For SSE clients that cannot set headers, `?token=<token>` is also accepted.

## Endpoints

| Method | Path | Body | Result |
|---|---|---|---|
| GET | `/v1/status` | - | Current global state, workspace, adaptive status, blackout and display percentages |
| GET | `/v1/displays` | - | Per-display number, title, key, percent and capability flags |
| GET | `/v1/events` | - | Server-Sent Events stream of `status` events |
| POST | `/v1/set` | `{"display": 2, "value": 55}` or `{"value": 55}` | Sets one display (number) or all displays (`all` / omitted) |
| POST | `/v1/profile` | `{"name": "Night"}` | Applies a saved preset/preset-like profile |
| POST | `/v1/blackout` | `{"enabled": true}` | Sets all displays to 0% or restores previous levels |

Invalid JSON, missing/invalid fields, and unknown displays are rejected without changing any
display. API actions use the same manual-override semantics as moving a slider in the UI.

## PowerShell

```powershell
$token = "YOUR_TOKEN"
$headers = @{ Authorization = "Bearer $token" }
$base = "http://127.0.0.1:47820"

Invoke-RestMethod "$base/v1/status" -Headers $headers

Invoke-RestMethod "$base/v1/set" -Method Post -Headers $headers `
  -ContentType "application/json" -Body '{"display":2,"value":55}'

Invoke-RestMethod "$base/v1/profile" -Method Post -Headers $headers `
  -ContentType "application/json" -Body '{"name":"Night"}'

# Event stream (PowerShell 7)
curl.exe -N -H "Authorization: Bearer $token" "$base/v1/events"
```

## curl

```bash
curl -H "Authorization: Bearer $token" http://127.0.0.1:47820/v1/status
curl -X POST -H "Authorization: Bearer $token" -H "Content-Type: application/json" \
  -d '{"value":40}' http://127.0.0.1:47820/v1/set
curl -N -H "Authorization: Bearer $token" http://127.0.0.1:47820/v1/events
```

## Home Assistant (REST command example)

```yaml
rest_command:
  lighter_set_night:
    url: "http://127.0.0.1:47820/v1/profile"
    method: POST
    headers:
      Authorization: "Bearer YOUR_TOKEN"
      Content-Type: "application/json"
    payload: '{"name": "Night"}'

  lighter_set_main:
    url: "http://127.0.0.1:47820/v1/set"
    method: POST
    headers:
      Authorization: "Bearer YOUR_TOKEN"
      Content-Type: "application/json"
    payload: '{"display": 1, "value": 45}'
```

If Home Assistant runs in another machine or container, keep the API loopback-only and expose
it only through a local tunnel/proxy you control; Lighter does not bind to non-loopback
interfaces in this phase.

## Stream Deck

Create a **System → Open** action (or a multi-action) that runs PowerShell:

```powershell
$h = @{ Authorization = "Bearer YOUR_TOKEN" }
Invoke-RestMethod "http://127.0.0.1:47820/v1/profile" -Method Post -Headers $h `
  -ContentType "application/json" -Body '{"name":"Work"}'
```

Use one button per preset/workspace task, and a blackout button:

```powershell
Invoke-RestMethod "http://127.0.0.1:47820/v1/blackout" -Method Post -Headers $h `
  -ContentType "application/json" -Body '{"enabled":true}'
```

## Optional secure LAN / phone control (Phase 9)

LAN access is a **separate, explicit opt-in** from the loopback API. The loopback service keeps
using the single static token; the LAN listener uses HTTPS with a local self-signed certificate
and per-device pairing tokens.

1. Open **Settings -> Integration -> Local network / phone control**.
2. Enable LAN access (default port `47821`) and press **Generate pairing code**.
3. On your phone, open the HTTPS URL shown in the status line (for example
   `https://192.168.1.20:47821/`) and accept the local certificate warning once.
4. Enter the 6-digit one-time code and a device name, then press **Pair**.

The built-in mobile page shows status, all-display brightness, profiles and blackout. Paired
devices can be revoked individually or all at once in Settings. Failed auth attempts are
rate-limited, and API calls are recorded in a short in-memory audit log shown in Diagnostics.
The Displays page shows a banner while LAN access is enabled.

The LAN listener binds `0.0.0.0` **only when you explicitly enable it in Settings**. It is never
started by default and no cloud account or tunnel is required. Keep it off on untrusted
networks, and revoke devices you no longer use.

## Security notes

- Keep the API disabled unless you need it.
- Treat the token like a password; regenerate it in Settings and save to revoke old clients.
- The listener is loopback-only and opt-in. LAN/mobile access is a separate future phase with
  pairing and transport security; do not port-forward `127.0.0.1`.
