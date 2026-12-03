# Planning extraction contract

The checked-in OpenAPI contract was captured before implementation from the source service on 2026-12-03. The new host owns only Planning persistence and exposes every Planning operation already published upstream. Source: https://github.com/five-smart-farm-creators/ichu-web-service .

Dependencies use existing authenticated HTTP resources rather than shared database tables: IAM `accounts/me` and `accounts/me/ranches`, ranch cattle and lots, and animal livestock-operation history. The caller bearer token is forwarded only to configured HTTPS origins (loopback HTTP is permitted for automated tests). Redirects are disabled and credentials are not logged. Clinical lookups carry the already authorized ranch and animal identifiers; lot ownership is searched only across authorized ranches.

The application and domain layers retain campaign, activity, nutrition and withdrawal rules. The isolated PostgreSQL database contains only the planning schema. Startup applies only Planning migrations; no upstream database is accessed. Authentication delegates verification and account state to IAM and never trusts a decoded JWT without verification. Missing tokens return 401, insufficient grants retain existing domain errors, and failed remote services return a sanitized 503.

Compatibility decisions: preserve `/api/v1`, camelCase, `leadDays`, `cattleId`, existing array responses, statuses and POST semantics. These differ from some MUST/SHOULD conventions in the Zalando guide and are retained to protect consumers. No proprietary Zalando infrastructure, headers or scopes are introduced. Existing serializable nutrition/withdrawal transactions and domain conflicts are retained. Lists remain unpaginated where the upstream API is unpaginated; changing those response envelopes needs consumer agreement.

Reference: https://opensource.zalando.com/restful-api-guidelines/ (API-first, security, formats, method semantics, errors, compatibility, pagination and concurrency appendices). This is not a claim of full guideline compliance.
