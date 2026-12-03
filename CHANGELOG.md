# Changelog

## [Unreleased]

### Added
- Standalone Planning host with an isolated PostgreSQL database and Planning-only migrations.
- Authenticated HTTP adapters for IAM, cattle/lot lookups and clinical-intervention verification.
- Preserved OpenAPI contract, Docker/Compose and Render deployment configuration.
- Standalone HTTP and PostgreSQL coverage for all 16 Planning operations and access failures.

### Changed
- Replaced in-process facades with remote ports while retaining public routes, payloads and domain rules.
- Passed the authorized ranch and animal identifiers into the internal clinical lookup port.
