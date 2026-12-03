# Hostpanel Enhance plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A provisioning plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs hosting accounts on an
[Enhance](https://enhance.com/) control panel. It is owned and published by Innovayse. It is an external plugin: a
separate .NET class library that references only the published `Hostpanel.Sdk` package and implements
`IProvisioningPanelPlugin`.

- Plugin id: `enhance`, type `Provisioning`, capabilities `provisioningPanel`, `provisioningPanelLogin`, `provisioningPanelPackages` and `provisioningPanelAccountRules`, server module `enhance`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Host: Hostpanel 0.12.0 or later, the first release that ships Hostpanel.Sdk 3.19.0, whose members the plugin calls (`PanelServerAddress`, `PublicHostname`, `CredentialsMissing` and the account rules).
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
| Create account | `GET customers?search=`, `GET plans`, `POST customers`, `POST logins?orgId=`, `GET orgs/{id}/logins`, `GET`/`POST members`, `PUT owner`, `GET`/`POST customers/{id}/subscriptions`, `GET`/`POST websites` | Every input is checked first (see below). The customer is looked up by its exact name, then each step reads what the panel already holds and does only what is missing: the owner, the subscription, the website. Whether the customer has an owner is read from the `ownerId` of its organisation record. When it has none, the client's login is found among the customer's logins by its e-mail address (or created), its membership is found by the login (or created) and that member is made the owner, so no member is picked by position. A repeat answers `AlreadyApplied` with the account's domain, and so does a repeat of a create that stopped half way, which it finishes. The plan is read only when it is needed, so a finished account stays finished when its plan has left the list, and an unknown plan for a new account is refused before anything is made. A create that is refused after this call made the customer removes it again. |
| Suspend, unsuspend | `GET orgs/{id}`, `PATCH orgs/{id}` with `isSuspended` | The state is read first, an account already in the wanted state is `AlreadyApplied`, and a refusal is read again before it is answered. |
| Terminate | `GET orgs/{id}`, `DELETE orgs/{id}?force=true` | An account that is gone, deleted or named by a reference that is not a UUID is `AlreadyApplied`. A refused delete of an account that is still there is `Refused`. The force switch removes the data; Enhance allows it to an owner, super administrator or support member of the platform organisation only, so any other token is refused as `AccessDenied`. |
| Change package | `GET customers/{id}/subscriptions`, `GET plans`, `PATCH orgs/{id}/subscriptions/{subscription}` with `planId` | The plan is the one named exactly as the host sends it. An account already on it is `AlreadyApplied`, answered before the plan list is read. |
| Change password | `GET orgs/{id}`, `GET orgs/{id}/logins`, `PUT v2/logins/{login}/password` | Sets the password of the login named by the `ownerLoginId` of the account's organisation record (the API description's "Set password for login", for administrators), but only when that login is one of the logins registered for the organisation; any other owner is refused as `Other`, because a login can belong to other organisations and its password would change for all of them. The password travels in the body only. A password the plugin cannot send, or that the panel rejects, is `PasswordRejected`; an organisation without an owner is refused as `Other`. A repeat sets the same password again and is a success. |
| Single sign on | `GET orgs/{id}`, `GET members/{id}/sso` | The link is Enhance's own one time sign in link for the member named by the `ownerId` of the account's organisation record. The plugin hands on only an https address on the panel host and port and refuses anything else with the reason `Other`. The link is a secret and is never logged. |
| Login details | `GET orgs/{id}`, `GET orgs/{id}/logins`, `GET orgs/{id}/websites` | The user name is the e-mail address of the owning login (the `ownerLoginId` of the organisation record, accepted only when it is one of the logins registered for the organisation), which is the name an Enhance login signs in with. The password is never reported, because the panel never reveals one. The domain is the first website, the server address is the one saved on the server, and the sign in address is the panel's plain address. An organisation without an owning login is refused as `Other`. |
| List packages | `GET orgs/{id}/plans` | The plans of the organisation by name. No limit is reported, because the plan listing carries no resource limits the plugin has checked against the API description. A plan with an empty name, and a plan whose name an earlier plan already has, is left out, so the names are unique. |
| Usage | `GET customers/{id}/subscriptions`, `GET subscriptions/{id}/bandwidth` | Disk used and the disk quota from the `diskspace` resource of the subscription (megabytes, reported in bytes), the traffic used this month in bytes, and the traffic quota from the `transfer` resource of the subscription (read in megabytes, see the assumptions below). |
| Account name rules | none | The host asks them where an operator saves a name (`IProvisioningPanelAccountRulesPlugin`). A new account follows the rules of the create (user name of 1 to 64 letters, digits, hyphens, underscores or dots; a domain of dot separated labels). An existing account is looser: any name that is not blank, not too long and safe to send, because another tool may have named the organisation. No request is made. |
| Test connection | `GET customers?limit=1`, `GET version` | A server without a token answers `CredentialsMissing`; an unusable token or a missing organisation answers `NotConfigured`. Never throws for a panel that cannot be reached. The account count is the total the panel reports for customers. |
| Reseller level | none | The plugin makes ordinary customer organisations only. A create or a listing for the reseller level is refused as `Other` without any request, and never answered with a customer organisation in its place. |
| List accounts | `GET customers`, `GET websites`, `GET customers/{id}/subscriptions` | Pages of 25 in reference order; the cursor is the reference of the last account of the page. Deleted customers are left out, and an account that vanished while it was read is skipped. The customer listing of Enhance takes an offset and a limit and cannot start after a key, so every page reads the whole listing of the organisation (up to 100 pages of 100 customers, and a longer listing is raised as a failure, never cut short) and cuts the page after the cursor from it. That keeps the listing complete and free of repeats while accounts come and go, at the price of one full read per page. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`. Each request uses a
client of its own, which is disposed after the call, and is sent so that the headers come back before the body is read:

- An answer must come from the panel's own address (scheme, host and port, checked on the request the answer carries)
  before its body is read or its status is trusted. A redirect to another host is refused, whatever it says.
- An answer that announces more than 4 MiB is refused without reading a byte of its body, and one that does not announce
  its length is read in counted pieces and cut off at 4 MiB.
- The body must arrive within 60 seconds of its headers, on the clock the plugin was built with. The host's transport
  bounds the wait for the headers.
- A connection that fails or breaks, a wait that runs out without the caller cancelling, an answer from another address
  and an answer that is too large are each raised as `EnhanceProtocolException` with a `Kind` (`TransportFailed`,
  `TimedOut`, `UnexpectedHost`, `TooLarge`) and no inner exception, because the transport's own text can name the address.
  A cancellation the caller asked for stays a cancellation.

The access token is sent only in the authorization header, never in an address, a log line or an exception.

### Input checks

Before any request a create checks the user name (1 to 64 ASCII letters, digits, hyphens, underscores or dots), the domain
(dot separated labels), the password, the e-mail address of the client (required, because it is the sign in name), the plan
name and the client's name (optional). Control characters, lone surrogates, U+FFFE and U+FFFF are refused everywhere. The
reasons are `UsernameInvalid`, `DomainInvalid`, `PasswordRejected`, `PackageUnknown` and, for the e-mail address and the
name, `Other`. A change of package checks the plan name the same way.

### Refusals and failures

A refusal reason is chosen from the request that was refused and the HTTP status only, never from the panel's text, which
may repeat what the caller sent. Only the statuses that the API description lists for a request are an outcome of it
(`Infrastructure/EnhanceDocumentedRefusals.cs` holds the table, written from https://apidocs.enhance.com/): 400, 403 and
404 for most requests, 409 as well for what creates a customer, a member or a subscription, 400, 403 and 409 for a login,
403 and 404 for the member list, 403 only for the login list and the sign in link, 404 only for the plan list, and none
for the version. HTTP 403 is `AccessDenied` and means a valid token without the permission. HTTP 401 means the token is not
accepted: the plugin raises `EnhanceAccessRejectedException`, and the connection test reports a failed authentication. A
server record that cannot be used raises `EnhanceServerSettingException`: no token, an organisation that is not a UUID, an
address that cannot name a panel, or an organisation the panel does not know. The connection test reports the first two
and the last as not configured and the address as unreachable. Every other status, among them 422, which the description
never lists, 429, 5xx, a redirect, and a 409 for a request that does not list one, raises `EnhanceProtocolException` of
the `UnexpectedStatus` kind, so the host retries. The connection test turns every `EnhanceProtocolException` into
`Unreachable` and lets any other exception, a cancellation included, pass.

## Server fields

The plugin has no settings of its own. The server record in Hostpanel supplies everything:

| Server field | Meaning for this plugin |
|---|---|
| Host name | The name the panel answers on; the address is built from it, so the certificate is checked against it. An IPv6 address is accepted. |
| Public host name | Optional. When saved, the sign in address shown to a client (the panel address of a create and of the login details) uses this name with the same scheme and port. Requests still go to the host name. A public name that cannot name a panel is ignored. |
| Port | The port of the panel. Empty means the default port of the scheme. |
| Use SSL | HTTPS when on, plain HTTP when off. With it off the access token travels in clear text, so switch it off only on a network you trust. |
| Organisation ID | The identifier (a UUID) of the organisation whose customers the plugin manages. The host shows this field for servers of this plugin, because the manifest sets `serverAccountIdLabel`, and passes the value as `PanelServerConnection.AccountId`. |
| Username | Not used by this plugin. |
| API token | An access token of that organisation. Secret. |

The organisation identifier is read from `PanelServerConnection.AccountId`. A server saved with the identifier in the user
name field (version 1.0.0) is reported as not configured until the identifier is entered in the Organisation ID field.
A panel with a self signed certificate works when the operator turns on the server setting that accepts it: the plugin
asks the transport for the client of the server, and the host trusts that one host name and port only.

## Dependencies

The plugin references `Microsoft.Extensions.Configuration` only because the SDK's `ProvisioningProviderBase` takes an
`IConfiguration` in its constructor and the host hands every plugin the configuration of its own section. This is the
documented plugin contract, and the plugin never reads a setting from it (the manifest declares none): the server and its
credentials arrive in each call. The package is therefore not a use of configuration below the root in the sense of the
workspace rule, and it leaves with the base class once the contract no longer needs it.

## Credentials

Use the platform organisation, or a reseller organisation whose customers should be managed. The token must be allowed to
create, read, suspend and delete customers, their logins and members, and to create subscriptions and websites. The API is
called below `/api/` on the panel's host name.

## Install

1. Download the signed ZIP from the plugin marketplace and check it against the `.sha256` file.
2. Add the public key of the release to the host (`PluginSigning__OperatorKeys__0__KeyId` and
   `PluginSigning__OperatorKeys__0__PublicKey`).
3. In Hostpanel open Settings, Plugin Manager, Install Plugin and upload the ZIP. Restart from the banner.
4. Open Integrations, enable the Enhance plugin, and add a server with the module Enhance.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.
[rules/plugin.md](rules/plugin.md) describes the steps: bump the version in the project file and in `plugin.json`, add a
`CHANGELOG.md` section, merge to `main` with a green `ci.yml`, push the tag `vX.Y.Z`, and approve the `release`
environment.

## What was checked against the API description

The tests run against a fake panel written from the OpenAPI description at https://apidocs.enhance.com/ (the file
`spec/oas3-api.yaml`, version 12.26.3), not against a real one. These points were read from it:

- The refusal statuses of each request (see above), and that no request lists 422.
- `GET orgs/{id}` and the customer listing return `ownerId` and `ownerLoginId`, both UUIDs, and the description gives no
  text for either. A member of the member list has an `id` and a `loginId` in the same pairing. `PUT orgs/{id}/owner`
  takes a `memberId`, described as the "membership id of the to-be owner", and `GET orgs/{id}/members/{member}/sso`
  takes a `member_id`, described as "the id of the member". That `ownerId` is that membership id is the plugin's
  reading, and it is listed under the assumptions below.
- `GET orgs/{id}/members/{member}/sso` names the organisation first and the member second, answers `201` with the link
  as a JSON string and lists no other status than 401 and 403. The tests pin that order of the two identifiers, the
  acceptance of `201` and the refusal of an answer that is not a JSON string.
- `GET orgs/{id}/customers` takes `offset`, `limit`, `search`, `status`, `planId`, `recursive`, `maxDepth`, `sortBy`
  (`id`, `name`, `status`, `subscriptionsCount`, `websitesCount` or `createdAt`) and `sortOrder`. It takes no key to
  start after, and no request of the whole description does: `offset` and `limit` are the only paging parameters it
  defines. A keyed cursor is therefore not on offer, and the account listing reads the whole customer listing for each
  page. Stopping the read at the end of the page would need the panel's order by `id` to be the plugin's order by
  reference; the description does not say so, so the plugin does not rely on it.

## Assumptions to verify against a real Enhance

The tests run against a fake panel written from the API description at https://apidocs.enhance.com/, not against a real
one. Check these on a test panel before the first release:

- The plan record is read only for its identifier and name. Whether it carries resource limits, and in which unit, is not confirmed from the API description (the page is a script rendered Swagger view that could not be read for this release), so the package listing reports no limits.
- The sign in address of the login details is the panel root. The path of Enhance's sign in page is not confirmed, so none is added.
- The single sign on link has no documented redirect target, so the target path of the host is ignored and the link opens the panel's landing page.
- The status values a website or an organisation passes through while the panel is still working on it are not confirmed, so no operation answers Pending and the usage reports no inode, mailbox, database or domain counts. Each is added once a panel shows the exact names.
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
- Setting the password of the owning login with `PUT v2/logins/{id}/password` is allowed to the token the server holds
  (an administrator of the organisation that owns the customers). The description says "allows admins to reset the
  password for a login" and lists 400, 401, 403 and 404; the meaning of 400 as a rejected password is the plugin's reading.
- The `diskspace` resource of a subscription is in megabytes. The API description names the `transfer` resource, the
  traffic quota of a plan, but gives no unit for it either; the plugin reads it in megabytes like the disk space. Check on a
  live panel that a plan with 2000 for transfer shows about 2 GB in the panel, otherwise the traffic limit the host's usage
  bar shows is wrong by the factor of the real unit.
- The sign in link answered by `GET members/{id}/sso` is an https address on the panel host. If Enhance signs members in on
  another host, the plugin refuses it (reason `Other`) instead of handing it on. How long the link stays valid, and whether
  it works once, is the panel's own rule: the API description does not say, and the plugin cannot shorten it.
- 401 is a rejected token for every request, although the description does not list it for all of them. The meaning given
  to 400 and 404 for each request (for instance 400 for a login is a rejected password) is the plugin's own reading.
- `ownerId` is the membership identifier and not a login identifier. The description gives it no text. What suggests it
  is that it sits beside `ownerLoginId` as the `id` of a member sits beside its `loginId`, and that `PUT owner` takes a
  membership id. Check on a real panel that the `ownerId` of a customer is the `id` that `GET orgs/{id}/members` lists
  for its owner, and that the sign in request addressed with it succeeds; otherwise the sign in for an owner fails.
- The sign in request answers `201` with a JSON string, as the description gives it. An answer of any other shape is
  raised as `MalformedAnswer` and nothing is handed on, so a different form fails loudly. Check the answer of a real
  panel.

## Gaps in the host

The plugin is built to the SDK contract. As of the Hostpanel checkout this was written against, the host cannot yet run it:

- `PluginActivator.CapabilityContracts` does not know `provisioningPanel`, so a plugin that lists it is left out as
  `CapabilityNotImplemented`.
- The host has no `IPanelTransport` implementation registered.
- `ProvisioningProviderFactory` and `ServerConnectionTester` do not look for plugin panels, and `ServerModule` is a fixed
  enum that is not mapped to the plugin's `serverModules` ids.
- Enhance keeps one login per e-mail address, so a second service for a client whose address already has a login on the
  panel is refused (`Other`) until the host can name an existing login.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

See `CONTRIBUTING.md` and `rules/`. In short: XML documentation on every type and member including private ones and
tests, braces on every block, one type per file, closed value sets are enums, and a secret is never logged or put in an
exception message.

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
