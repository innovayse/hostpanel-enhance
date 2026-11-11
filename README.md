# Hostpanel Enhance plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A provisioning plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs hosting accounts on an
[Enhance](https://enhance.com/) control panel. It is owned and published by Innovayse. It is an external plugin: a
separate .NET class library that references only the published `Hostpanel.Sdk` package and implements
`IProvisioningPanelPlugin`.

- Plugin id: `enhance`, type `Provisioning`, capability `provisioningPanel`, server module `enhance`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.5.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves every Enhance server. The host sends the server with each call, and the plugin keeps no state.
An Enhance hosting account is a **customer organisation** with a login that owns it, a subscription to a plan and a
website. The customer organisation is named after the user name the host chooses before the first create, so the user
name is how the plugin finds the account again. The provisioning reference of an account is the identifier (a UUID) of
its customer organisation.

| Host operation | Enhance API | Notes |
|---|---|---|
| Create account | `GET customers?search=`, `GET plans`, `POST customers`, `POST logins?orgId=`, `GET orgs/{id}/logins`, `GET`/`POST members`, `PUT owner`, `GET`/`POST customers/{id}/subscriptions`, `GET`/`POST websites` | Every input is checked first (see below). The customer is looked up by its exact name, then each step reads what the panel already holds and does only what is missing: the owner, the subscription, the website. A repeat answers `AlreadyApplied` with the account's domain, and so does a repeat of a create that stopped half way, which it finishes. The plan is read only when it is needed, so a finished account stays finished when its plan has left the list, and an unknown plan for a new account is refused before anything is made. A create that is refused after this call made the customer removes it again. |
| Suspend, unsuspend | `GET orgs/{id}`, `PATCH orgs/{id}` with `isSuspended` | The state is read first, an account already in the wanted state is `AlreadyApplied`, and a refusal is read again before it is answered. |
| Terminate | `GET orgs/{id}`, `DELETE orgs/{id}?force=true` | An account that is gone, deleted or named by a reference that is not a UUID is `AlreadyApplied`. A refused delete of an account that is still there is `Refused`. The force switch removes the data; Enhance allows it to an owner, super administrator or support member of the platform organisation only, so any other token is refused as `AccessDenied`. |
| Change package | `GET customers/{id}/subscriptions`, `GET plans`, `PATCH orgs/{id}/subscriptions/{subscription}` with `planId` | The plan is the one named exactly as the host sends it. An account already on it is `AlreadyApplied`, answered before the plan list is read. |
| Change password | none | `NotSupported`. Enhance has no administrator operation that sets the password of a login: a login changes its own password with the current one, or recovers it by e-mail. |
| Single sign on | `GET members`, `GET members/{id}/sso` | The link is Enhance's own one time sign in link for the owner of the account. The plugin hands on only an https address on the panel host and raises anything else. The link is a secret and is never logged. |
| Usage | `GET customers/{id}/subscriptions`, `GET subscriptions/{id}/bandwidth` | Disk used and the disk quota from the `diskspace` resource of the subscription (megabytes, reported in bytes), and the traffic used this month in bytes. The traffic quota is not reported. |
| Test connection | `GET customers?limit=1`, `GET version` | Never throws for a panel that cannot be reached. The account count is the total the panel reports for customers. |
| List accounts | `GET customers`, `GET websites`, `GET customers/{id}/subscriptions` | Pages of 25 in reference order; the cursor is the reference of the last account of the page. Deleted customers are left out, and an account that vanished while it was read is skipped. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`. Each request uses a
client of its own with the response buffer limited to 4 MiB, so an answer that is larger, or a stream that never ends, is
cut off. The access token is sent only in the authorization header, never in an address, a log line or an exception.

### Input checks

Before any request a create checks the user name (1 to 64 ASCII letters, digits, hyphens, underscores or dots), the domain
(dot separated labels), the password, the e-mail address of the client (required, because it is the sign in name), the plan
name and the client's name (optional). Control characters, lone surrogates, U+FFFE and U+FFFF are refused everywhere. The
reasons are `UsernameInvalid`, `DomainInvalid`, `PasswordRejected`, `PackageUnknown` and, for the e-mail address and the
name, `Other`. A change of package checks the plan name the same way.

### Refusals and failures

A refusal reason is chosen from the request that was refused and the HTTP status only, never from the panel's text, which
may repeat what the caller sent. HTTP 403 is `AccessDenied` and means a valid token without the permission. HTTP 401 means
the token is not accepted: the plugin raises `EnhanceAccessRejectedException`, and the connection test reports a failed
authentication. A server record that cannot be used raises `EnhanceServerSettingException`: no token, an organisation
that is not a UUID, an address that cannot name a panel, or an organisation the panel does not know. The connection test
reports the first two and the last as not configured and the address as unreachable. HTTP 429, 5xx and any status the API
does not use raise `EnhanceProtocolException`, so the host retries.

## Credentials

The host server record supplies the **organisation identifier** (a UUID) in its user name and an **access token** of that
organisation in its **API token**. Use the platform organisation, or a reseller organisation whose customers should be
managed. The token must be allowed to create, read, suspend and delete customers, their logins and members, and to
create subscriptions and websites. Leave the port empty for the default port of the scheme. Enhance is reached over HTTPS
when the server's SSL setting is on. The API is called below `/api/` on the panel's host name.

## Settings

None. Everything the plugin needs arrives with the server.

## Assumptions to verify against a real Enhance

The tests run against a fake panel written from the API description at https://apidocs.enhance.com/, not against a real
one. Check these on a test panel before the first release:

- The API answers below `/api/` on the control panel host name. The description does not name its server.
- `GET customers` honours `search` (part of a name, any case), `offset` and `limit` with 100 per page, and a customer name
  is unique, because the name is the key of an account.
- A customer is created with its name only, its owner is a login created with `POST logins?orgId=<customer>`, made a
  member with the `SuperAdmin` role and then made the owner with `PUT owner`.
- The logins registered for a customer are listed by `GET orgs/{customer}/logins`, which includes a login created for it by
  an earlier attempt. The plugin relies on this to finish a create that stopped between the login and the membership.
- A customer is suspended with `PATCH orgs/{id}` and `isSuspended`, and reads as suspended when its status is `suspended` or
  `suspendedBy` is set. A customer the panel marks `deleted` is treated as gone.
- `DELETE orgs/{id}?force=true` removes the customer at once with its data.
- `GET customers/{id}/subscriptions` below the organisation lists the customer's subscriptions to its plans, and
  `PATCH orgs/{customer}/subscriptions/{id}` accepts `planId`.
- The `diskspace` resource of a subscription is in megabytes. The unit of the traffic quota is not documented, so it is not
  reported.
- The sign in link answered by `GET members/{id}/sso` is an https address on the panel host. If Enhance signs members in on
  another host, the plugin raises it instead of handing it on.
- The statuses 400, 403, 404, 409 and 422 are final refusals, and 401 is a rejected token. The meaning given to 400 and 404
  for each request (for instance 400 for a login is a rejected password) is the plugin's own reading.

## Gaps in the host

The plugin is built to the SDK contract. As of the Hostpanel checkout this was written against, the host cannot yet run it:

- `PluginActivator.CapabilityContracts` does not know `provisioningPanel`, so a plugin that lists it is left out as
  `CapabilityNotImplemented`.
- The host has no `IPanelTransport` implementation registered.
- `ProvisioningProviderFactory` and `ServerConnectionTester` do not look for plugin panels, and `ServerModule` is a fixed
  enum that is not mapped to the plugin's `serverModules` ids.
- `PanelServerConnection` has no organisation member, so the organisation identifier is saved in the user name field.
- Enhance keeps one login per e-mail address, so a second service for a client whose address already has a login on the
  panel is refused (`Other`) until the host can name an existing login.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The Enhance name and logo belong to their owner and are used here only to identify the integration. The logo comes from
the Enhance website (https://enhance.com/).

- `src/Innovayse.Hostpanel.Plugins.Enhance/assets/icon.svg` is the mark, from the website's own favicon
  (https://enhance.com/favicon.svg), unaltered except that `role="img"` and a `<title>` were added.
- `design/enhance-logo.svg` is the logo of the website's page header, the `logo-blue` symbol: its paths and colours are
  unchanged, and it only has an `xmlns`, a `role` and a `<title>`, with the symbol's `viewBox` as its own.
- The cover and the screenshots show the logo on the dark purple ground it is made for (its wordmark is white), with clear
  space of at least half its height around it.
