# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-03

### Added

- The account name rules are supported (`provisioningPanelAccountRules`). The host asks them where an operator saves a user name or a primary domain, so a name the create would refuse fails at save time. A new account follows the rules of the create; an existing account only has to be non blank, short enough and safe to send. No request is made to the panel.
- A server with a public host name (`PanelServerConnection.PublicHostname`) shows the client that name as the panel address, in the create result and the login details. Requests still go to the host name, and a public name that cannot name a panel is ignored.
- A server without an API token is reported by the connection test as `CredentialsMissing`. A token that cannot be sent, and a missing organisation, stay `NotConfigured`.

### Changed

- The plugin is built on Hostpanel.Sdk 3.19.0 (`sdkPackageVersion` in the manifest). `minHostVersion` is now 0.12.0, the first host release that ships it.
- The other items of issue 8 were settled by earlier releases (traffic quota, password change, listing page size, super administrator role, empty settings member). The rest need a generic SDK capability or a panel feature the API description does not offer, and stay open there.

## [1.3.1] - 2026-11-25

### Fixed

- A sign in link that is not an https address on the panel itself (another host, another port, plain http, user
  information, or no address) is now a refusal with the reason `Other`, like the other sign in refusals, instead of an
  exception that the host answers with a gateway error. The link is not logged; the log says only that it was not handed on.

### Changed

- The tests now cover a link answer that is not JSON, which still throws without repeating the body, and a link on
  another host through the whole plugin.
- `minHostVersion` is now 0.9.0. The 1.3.0 entry named 0.8.0, but that host ships Hostpanel.Sdk 3.10.0, and a host refuses a
  plugin built on a newer SDK than its own, so 0.9.0 is the first host release that can load this plugin.

## [1.3.0] - 2026-11-21

### Added

- Login details are supported (`provisioningPanelLogin`). They carry the e-mail address of the owning login as the user name, no password (the panel never reveals one), the domain of the first website, the server address and the panel address.
- The package listing is supported (`provisioningPanelPackages`). It lists the plans of the organisation by name, with no limits, and leaves out a plan with an empty name or a name an earlier plan already has.
- A create or a listing for the reseller level is refused as `Other` without any request, so a reseller request never ends in a customer organisation made in its place.

### Changed

- Finding the owning login is done in one place and shared by the password change and the login details. The client lists logins with their e-mail addresses instead of identifiers only.

## [1.2.0]

### Changed

- The plugin is built on Hostpanel.Sdk 3.11.0.
- The address of the panel is built by the SDK's `PanelServerAddress` and no longer by a copy in the endpoint. Without a saved
  port the address carries none, so it stays the ordinary web port of its scheme (443 over HTTPS, 80 over plain HTTP). The
  plugin still refuses a host name that is too long or holds a character that cannot be sent, and any address the SDK
  refuses, as the address setting. The unused port range constants are removed, and a test pins the brackets of an IPv6
  literal.
- `minHostVersion` is now 0.8.0, the first host release that ships Hostpanel.Sdk 3.11.0. The plugin calls `PanelServerAddress`, which is new in 3.11.0, and an older host does not have it, so the call would fail there with a missing type error.

## [1.1.0]

### Added

- Changing a password is supported. The plugin sets the password of the login that owns the customer organisation with
  the panel's administrator operation `PUT v2/logins/{id}/password`, found in the API description (version 12.26.3). The
  login is the `ownerLoginId` of the organisation's record. A password the plugin cannot send, or that the panel's policy
  rejects, is refused as `PasswordRejected`, and a token without the permission as `AccessDenied`.
- The usage reports the traffic quota, read from the `transfer` resource of the plan's subscription. The API description
  names the resource but gives no unit for it, so it is read in megabytes like the disk space resource, and the README
  lists that for a check on a live panel.
- The manifest has an empty `settings` member, so the three panel plugins declare their settings the same way.

### Changed

- `minHostVersion` is 0.5.0 (it was 0.4.0). The plugin calls `IPanelTransport.CreateClient(PanelServerConnection)`,
  which needs SDK 3.7.0, and 0.5.0 is the first host release that ships it. On an older host the call failed with a
  missing method error.
- A password change sets the password of the owning login only when that login is registered for the organisation, because
  a login can belong to other organisations and its password would change for all of them. Any other owner is refused.
- The page size of the account listing is `EnhanceLimits.AccountsPerPage`, next to the plugin's other limits, with the
  reason for 25 written down.
- The doc comment of the super administrator role says why it is the role a new member gets: ownership is passed on only
  by making an existing member the owner, which demotes the previous owner to this role.
- The README no longer says the panel has no administrator operation for a password.

## [1.0.1]

### Added

- The organisation identifier has its own field on the server form (`serverAccountIdLabel`, with texts in English,
  Russian and Armenian) and is read from `PanelServerConnection.AccountId`. The user name field is no longer used, so a
  server saved with the identifier in the user name is reported as not configured until the identifier is entered in the
  new field. There is no fallback read.
- The client is taken with `IPanelTransport.CreateClient(PanelServerConnection)`, so the operator's setting that accepts
  a self signed certificate works for an Enhance server.
- Tests run `PluginHttpContract.AssertRedirectIsNotFollowedAsync` and `PanelTransportContract` (self signed refused by
  default, accepted for the allowed server only), and pin that the user name is not read as the organisation.
- Tests pin the address of the sign in request (the organisation first, the member second), the acceptance of its `201`
  answer and the refusal of a sign in answer that is not a JSON string.

### Changed

- Built on `Hostpanel.Sdk` 3.7.0.
- Every call goes through `PluginHttp`: the send with a deadline, the bounded read of the answer, the check of the final
  address and the wrapping of a connection fault replace the plugin's own copies. A fault arrives as `PluginHttpException`
  and is turned into the plugin's `EnhanceProtocolException` in one place.
- `EnhanceNewLogin` and `EnhanceNewLoginWire` print `SecretMask.Text`, and the plugin's own `EnhanceSecretMask` is
  deleted.
- The README separates what the Enhance API description says about `ownerId`, the sign in answer and paging (read from
  description version 12.26.3) from what stays an assumption until it is tried on a real panel: that `ownerId` is the
  membership identifier, and the shape of the sign in answer. The API offers no key to start a customer listing after,
  since `offset` and `limit` are the only paging parameters of the whole description, so the account listing still reads
  the whole customer listing for each page.
- `.editorconfig` is trimmed to what this plugin uses and is saved with LF line endings.

## [1.0.0] - 2026-11-12

### Added

- First release: the Enhance panel plugin for Hostpanel, built on `Hostpanel.Sdk` 3.5.0. It creates accounts as customer organisations with an owner, a subscription to a plan and a website, suspends, unsuspends and terminates them, changes the plan, issues Enhance's own one time sign in link, reads usage, tests the connection and lists accounts for reconciliation. Changing a password is answered as not supported, because Enhance has no administrator operation for it.
- The icon, cover and screenshots use the official Enhance logo, unchanged.
- The panel is reached with the headers read first: an answer must come from the panel's own address, an announced length over 4 MiB is refused unread, the body is read in counted pieces under a 60 second deadline, and a connection that fails, a wait that runs out or an answer that is too large is raised as a typed failure with no inner exception. Only the statuses the Enhance API description lists for a request are an outcome of it; any other status raises.
- The owner of an account is read from the organisation record, and a half finished create finds the member of the client's login instead of taking the first member.
