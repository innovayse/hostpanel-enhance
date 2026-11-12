# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-12

### Added

- First release: the Enhance panel plugin for Hostpanel, built on `Hostpanel.Sdk` 3.5.0. It creates accounts as customer organisations with an owner, a subscription to a plan and a website, suspends, unsuspends and terminates them, changes the plan, issues Enhance's own one time sign in link, reads usage, tests the connection and lists accounts for reconciliation. Changing a password is answered as not supported, because Enhance has no administrator operation for it.
- The icon, cover and screenshots use the official Enhance logo, unchanged.
- The panel is reached with the headers read first: an answer must come from the panel's own address, an announced length over 4 MiB is refused unread, the body is read in counted pieces under a 60 second deadline, and a connection that fails, a wait that runs out or an answer that is too large is raised as a typed failure with no inner exception. Only the statuses the Enhance API description lists for a request are an outcome of it; any other status raises.
- The owner of an account is read from the organisation record, and a half finished create finds the member of the client's login instead of taking the first member.
