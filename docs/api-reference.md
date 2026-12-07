# API Reference

This document provides detailed reference for the NuxAI Memory Store REST API.

## Base URL

The service runs at the configured host and port. Default development URL: `http://127.0.0.1:5081`

All endpoints are under the `/Memories` route prefix.

## Authentication

All endpoints require API key authentication via the `Authorization` header:

```
Authorization: Bearer <api-key>
```

or raw:

```
Authorization: <api-key>
```

The API key is configured via `securitySettings.apiKey` (environment variable `SecuritySettings__ApiKey`).

## Endpoints

### Create Memory

Creates a new memory record.

**Request**
```
POST /Memories
Content-Type: application/json
Authorization: Bearer <api-key>

{
  "content": "string",
  "summary": "string",
  "tags": ["string"],
  "source": "string",
  "confidence": 0.95
}
```

**Request Fields**

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| content | string | Yes | Free-text memory content; maximum from `limitsSettings.maxContentLength` (default 20,000) |
| summary | string | No | Optional summary; defaults to empty; maximum from `limitsSettings.maxSummaryLength` (default 512) |
| tags | array | No | Optional tags; trimmed, lower-cased, de-duplicated and validated against the configured count and length limits |
| source | string | Yes | Free-text source identifier |
| confidence | decimal | Yes | Confidence value (0.0 to 1.0) |
| id | string | No | Ignored if provided; server generates a new GUID |

**Response**

Returns NuciAPI success response (200 OK) with no body. The created memory's identifier is not returned in the response.

**Example**
```bash
curl -X POST "http://127.0.0.1:5081/Memories" \
  -H "Authorization: Bearer ${NUXAI_MEMORY_STORE_API_KEY}" \
  -H "Content-Type: application/json" \
  -d '{"content": "User prefers concise responses", "source": "profile", "confidence": 0.95}'
```

---

### Get All Memories

Retrieves one budget-safe page of memory records ordered by revision time (descending), then
creation time (descending).

**Request**
```
GET /Memories?page=1&pageSize=50
Authorization: Bearer <api-key>
```

Both query parameters are optional. `page` defaults to `1` and must be at least `1`; `pageSize`
defaults to `limitsSettings.defaultPageSize` (default `50`) and must be between `1` and
`limitsSettings.maxPageSize` (default `200`). Non-numeric, zero and out-of-range values return
`400 Bad Request`.

**Response**
```json
{
  "memories": [
    {
      "id": "string",
      "createdDateTime": "2024-01-15T10:30:00.0000000+00:00",
      "updatedDateTime": "2024-01-15T11:00:00.0000000+00:00",
      "content": "string",
      "summary": "string",
      "tags": ["string"],
      "source": "string",
      "confidence": 0.95
    }
  ],
  "count": 1,
  "page": 1,
  "pageSize": 50,
  "totalCount": 1,
  "totalPages": 1,
  "hasMore": false,
  "nextPage": null
}
```

**Response Fields**

| Field | Type | Description |
|-------|------|-------------|
| memories | array | Collection of memory records in the current page |
| count | integer | Number of records in the current page |
| page | integer | Current page number |
| pageSize | integer | Requested or configured page size |
| totalCount | integer | Total number of stored records |
| totalPages | integer | Total number of budget-safe pages |
| hasMore | boolean | Whether a further page exists |
| nextPage | integer or null | Number of the next page, or `null` on the last page |

**Ordering Rules**
1. Records with `updatedDateTime` are ordered by that field descending
2. Records without `updatedDateTime` (null) are ordered by `createdDateTime` descending
3. Updated records always appear before never-updated records

---

### Get Memory Summaries

Retrieves one budget-safe page of memory summaries ordered by revision time (descending), then
creation time (descending). Summary records never include `content`, `source` or `confidence`, so a
client can survey a large store without exhausting the response budget.

**Request**
```
GET /Memories/summaries?page=1&pageSize=50
Authorization: Bearer <api-key>
```

Both query parameters are optional and follow the same rules as `GET /Memories`: `page` defaults to
`1` and must be at least `1`; `pageSize` defaults to `limitsSettings.defaultPageSize` (default `50`)
and must be between `1` and `limitsSettings.maxPageSize` (default `200`). Non-numeric, zero and
out-of-range values return `400 Bad Request`.

**Response**
```json
{
  "summaries": [
    {
      "id": "string",
      "createdDateTime": "2024-01-15T10:30:00.0000000+00:00",
      "updatedDateTime": "2024-01-15T11:00:00.0000000+00:00",
      "summary": "string",
      "tags": ["string"]
    }
  ],
  "count": 1,
  "page": 1,
  "pageSize": 50,
  "totalCount": 1,
  "totalPages": 1,
  "hasMore": false,
  "nextPage": null
}
```

**Response Fields**

| Field | Type | Description |
|-------|------|-------------|
| summaries | array | Collection of summary records in the current page |
| count | integer | Number of records in the current page |
| page | integer | Current page number |
| pageSize | integer | Requested or configured page size |
| totalCount | integer | Total number of stored records |
| totalPages | integer | Total number of budget-safe pages |
| hasMore | boolean | Whether a further page exists |
| nextPage | integer or null | Number of the next page, or `null` on the last page |

The page stops at `limitsSettings.maxSummaryPageCharacters` (default `9,000`) before the record
count ceiling when necessary. Continue requesting `nextPage` while `hasMore` is `true`. A summary
record contains only `id`, `createdDateTime`, `updatedDateTime`, `summary` and `tags`; it never carries
`content`, `source` or `confidence`.

**Error Responses**
- 400 Bad Request: invalid `page` or `pageSize`
- 500 Internal Server Error: authentication failure, repository errors, or unhandled exceptions

---

### Get Memories by Tag

Retrieves one budget-safe page of full memory records carrying an exact tag token. The tag is trimmed
and lower-cased before matching; tag matching is case-insensitive and does not match substrings.

**Request**
```
GET /Memories/by-tag/profile?page=1&pageSize=50
Authorization: Bearer <api-key>
```

The `tag` route segment must satisfy the normal tag format (`^[a-z0-9][a-z0-9._-]*$`) after
trimming and lower-casing. The optional pagination parameters follow `GET /Memories`: `page` defaults
to `1`, `pageSize` defaults to `limitsSettings.defaultPageSize` and cannot exceed
`limitsSettings.maxPageSize`. A well-formed tag with no matches returns `200` with an empty page.

The response uses the same `memories` collection shape and pagination metadata as `GET /Memories`.
Its records contain complete memory fields, including `summary` and `tags`. The page uses
`limitsSettings.maxFullMemoryPageCharacters` and canonical revision ordering.

**Error Responses**
- 400 Bad Request: malformed tag or invalid pagination
- 500 Internal Server Error: authentication failure, repository errors, or unhandled exceptions

---

### Get Memory Summaries by Tag

Retrieves one budget-safe page of summary projections carrying an exact tag token. The tag is trimmed
and lower-cased before matching; tag matching is case-insensitive and does not match substrings.

**Request**
```
GET /Memories/summaries/by-tag/profile?page=1&pageSize=50
Authorization: Bearer <api-key>
```

The route tag and pagination parameters follow `GET /Memories/by-tag/{tag}`. A well-formed tag with no
matches returns `200` with an empty page.

The response uses the same `summaries` collection shape and pagination metadata as
`GET /Memories/summaries`. Records contain only `id`, `createdDateTime`, `updatedDateTime`, `summary`
and `tags`; `content`, `source` and `confidence` are never returned. The page uses
`limitsSettings.maxSummaryPageCharacters` and canonical revision ordering.

**Error Responses**
- 400 Bad Request: malformed tag or invalid pagination
- 500 Internal Server Error: authentication failure, repository errors, or unhandled exceptions

---

### Search Memories

Retrieves one budget-safe page of full memory records matching a regular-expression pattern. The
pattern is matched case-insensitively against each record's `content`, `summary` and `tags`.

**Request**
```
GET /Memories/search?pattern=^User&page=1&pageSize=50
Authorization: Bearer <api-key>
```

`pattern` is required. It must not be blank, must not exceed
`limitsSettings.maxSearchPatternLength` (default `256`) characters, and must be a valid .NET regular
expression. Matching uses `RegexOptions.IgnoreCase | RegexOptions.CultureInvariant` and the
`limitsSettings.searchTimeoutMilliseconds` match timeout (default `200` ms). URL-encode the pattern
when it contains reserved characters, for example `%5EUser%20(prefers%7Clikes)`. A well-formed
pattern with no matches returns `200` with an empty page; a pattern that cannot be evaluated within
the timeout returns `400 Bad Request`.

The optional pagination parameters follow `GET /Memories`: `page` defaults to `1`, `pageSize`
defaults to `limitsSettings.defaultPageSize` and cannot exceed `limitsSettings.maxPageSize`. A page
beyond the last page returns an empty collection with its totals preserved.

The response uses the same `memories` collection shape and pagination metadata as `GET /Memories`.
Its records contain complete memory fields, including `summary` and `tags`. The page uses
`limitsSettings.maxFullMemoryPageCharacters` and canonical revision ordering. Matching is a full
scan bounded by the match timeout.

**Error Responses**
- 400 Bad Request: missing, blank, over-length, invalid or timed-out pattern, or invalid pagination
- 500 Internal Server Error: authentication failure, repository errors, or unhandled exceptions

---

### Search Memory Summaries

Retrieves one budget-safe page of summary projections matching a regular-expression pattern. The
pattern is matched case-insensitively against each record's `summary` and `tags`; record `content`
is never inspected, so a content-only match is excluded.

**Request**
```
GET /Memories/summaries/search?pattern=concise&page=1&pageSize=50
Authorization: Bearer <api-key>
```

The pattern and pagination parameters follow `GET /Memories/search`. A well-formed pattern with no
matches returns `200` with an empty page.

The response uses the same `summaries` collection shape and pagination metadata as
`GET /Memories/summaries`. Records contain only `id`, `createdDateTime`, `updatedDateTime`, `summary`
and `tags`; `content`, `source` and `confidence` are never returned. The page uses
`limitsSettings.maxSummaryPageCharacters` and canonical revision ordering.

**Error Responses**
- 400 Bad Request: missing, blank, over-length, invalid or timed-out pattern, or invalid pagination
- 500 Internal Server Error: authentication failure, repository errors, or unhandled exceptions

---

### Get Tags

Retrieves one budget-safe page of distinct tags across every stored memory. Tags are normalised
(trimmed and lower-cased) before de-duplication and sorted in ordinal ascending order, so a client
can discover the available filter vocabulary without reading memory content.

**Request**
```
GET /Memories/tags?page=1&pageSize=50
Authorization: Bearer <api-key>
```

Both query parameters are optional and follow the same rules as `GET /Memories`: `page` defaults to
`1` and must be at least `1`; `pageSize` defaults to `limitsSettings.defaultPageSize` (default `50`)
and must be between `1` and `limitsSettings.maxPageSize` (default `200`). Non-numeric, zero and
out-of-range values return `400 Bad Request`.

**Response**
```json
{
  "tags": ["mcp", "preferences", "profile"],
  "count": 3,
  "page": 1,
  "pageSize": 50,
  "totalCount": 3,
  "totalPages": 1,
  "hasMore": false,
  "nextPage": null
}
```

**Response Fields**

| Field | Type | Description |
|-------|------|-------------|
| tags | array | Distinct tags in the current page, ordinal ascending |
| count | integer | Number of tags in the current page |
| page | integer | Current page number |
| pageSize | integer | Requested or configured page size |
| totalCount | integer | Total number of distinct tags |
| totalPages | integer | Total number of budget-safe pages |
| hasMore | boolean | Whether a further page exists |
| nextPage | integer or null | Number of the next page, or `null` on the last page |

The page stops at `limitsSettings.maxSummaryPageCharacters` (default `9,000`) before the record
count ceiling when necessary. Continue requesting `nextPage` while `hasMore` is `true`. A page
beyond the last page returns an empty `tags` array with its totals preserved. The response never
contains memory content.

**Error Responses**
- 400 Bad Request: invalid `page` or `pageSize`
- 500 Internal Server Error: authentication failure, repository errors, or unhandled exceptions

---

### Get Memories in Batch

Retrieves several memory records by identifier in one response. Records are returned in request
order, and the response is bounded by `limitsSettings.maxResponseCharacters` (default `24,000`).

**Request**
```
GET /Memories/batch?ids=first-id&ids=second-id,third-id
Authorization: Bearer <api-key>
```

`ids` may be repeated, comma-separated, or a mixture of both. Each value is trimmed and split on
commas, and duplicates are removed case-insensitively before retrieval. At least one identifier is
required, no identifier may be blank, and the number of distinct identifiers must not exceed
`limitsSettings.maxBatchIdentifiers` (default `100`).

**Response**
```json
{
  "memories": [
    {
      "id": "string",
      "createdDateTime": "2024-01-15T10:30:00.0000000+00:00",
      "updatedDateTime": "2024-01-15T11:00:00.0000000+00:00",
      "content": "string",
      "summary": "string",
      "tags": ["string"],
      "source": "string",
      "confidence": 0.95
    }
  ],
  "count": 1,
  "missingIds": ["unknown-id"],
  "omittedIds": ["budget-omitted-id"]
}
```

**Response Fields**

| Field | Type | Description |
|-------|------|-------------|
| memories | array | Records included in the response, in request order |
| count | integer | Number of records in `memories` |
| missingIds | array | Requested identifiers that do not exist, in request order |
| omittedIds | array | Requested identifiers that exist but were excluded because the response character budget was reached, in request order |

The response carries no pagination metadata. `missingIds` and `omittedIds` are distinct:
`missingIds` lists identifiers that do not exist, while `omittedIds` lists existing records withheld
by the response budget. Re-request `omittedIds` in a smaller batch, or one identifier at a time,
until the list is empty.

**Error Responses**
- 400 Bad Request: no identifiers, a blank identifier, or more than `limitsSettings.maxBatchIdentifiers` identifiers
- 500 Internal Server Error: authentication failure, repository errors, or unhandled exceptions

---

### Get Memory by ID

Retrieves a single memory record by its identifier.

**Request**
```
GET /Memories/{id}
Authorization: Bearer <api-key>
```

**Path Parameters**

| Parameter | Type | Description |
|-----------|------|-------------|
| id | string | Memory identifier (GUID) |

**Response**
```json
{
  "id": "string",
  "createdDateTime": "2024-01-15T10:30:00.0000000+00:00",
  "updatedDateTime": "2024-01-15T11:00:00.0000000+00:00",
  "content": "string",
  "summary": "string",
  "tags": ["string"],
  "source": "string",
  "confidence": 0.95
}
```

**Error Responses**
- 500 Internal Server Error: Memory not found or repository error

---

### Update Memory

Updates an existing memory record. Preserves the original creation timestamp.

**Request**
```
PUT /Memories
Content-Type: application/json
Authorization: Bearer <api-key>

{
  "id": "string",
  "content": "string",
  "summary": "string",
  "tags": ["string"],
  "source": "string",
  "confidence": 0.95
}
```

**Request Fields**

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| id | string | Yes | Memory identifier to update |
| content | string | Yes | New content; maximum from `limitsSettings.maxContentLength` (default 20,000) |
| summary | string | No | Replacement summary; defaults to empty; maximum from `limitsSettings.maxSummaryLength` (default 512) |
| tags | array | No | Replacement tags; trimmed, lower-cased, de-duplicated and validated against the configured count and length limits |
| source | string | Yes | New source |
| confidence | decimal | Yes | New confidence value |

**Response**

Returns NuciAPI success response (200 OK) with no body.

**Behavior**
- Retrieves existing record to preserve `createdDateTime`
- Sets `updatedDateTime` to current server time
- Fails if memory with given ID does not exist

---

### Delete Memory

Deletes a memory record by its identifier.

**Request**
```
DELETE /Memories/{id}
Authorization: Bearer <api-key>
```

**Path Parameters**

| Parameter | Type | Description |
|-----------|------|-------------|
| id | string | Memory identifier (GUID) |

**Response**

Returns NuciAPI success response (200 OK) with no body.

**Error Responses**
- 500 Internal Server Error: Memory not found or repository error

---

## Error Handling

All endpoints use NuciAPI middleware for exception handling. Common error responses:

| Status Code | Condition |
|-------------|-----------|
| 400 Bad Request | Malformed JSON, content/summary/tags exceeding the configured write-time limit, an invalid batch identifier list, invalid pagination, a malformed tag, or a missing, blank, over-length, invalid or timed-out search pattern |
| 415 Unsupported Media Type | Missing or incorrect Content-Type header |
| 500 Internal Server Error | Authentication failure, repository errors, or unhandled exceptions |

Authentication failures return 500 (not 401/403) due to NuciAPI middleware behavior.

---

## Data Types

### Memory Record

| Field | Type | Format | Nullable |
|-------|------|--------|----------|
| id | string | GUID | No |
| createdDateTime | string | ISO 8601 with 7 decimal places | No |
| updatedDateTime | string | ISO 8601 with 7 decimal places | Yes |
| content | string | Free text | No (empty allowed) |
| summary | string | Configured character limit | No (empty allowed) |
| tags | array | Normalized lowercase labels | No (empty allowed) |
| source | string | Free text | No (empty allowed) |
| confidence | decimal | 0.0 to 1.0 | No |

### Timestamp Format

All timestamps use format: `yyyy-MM-ddTHH:mm:ss.fffffffK` (e.g., `2024-01-15T10:30:00.0000000+00:00`)

---

## Rate Limiting

No rate limiting is implemented by the application. Deployments should implement rate limiting at the reverse proxy or infrastructure level if required.

---

## Route Segments

A literal first path segment after `/Memories` is routed to its dedicated action instead of
`GET /Memories/{id}` because literal segments take precedence over route parameters. The
`summaries`, `batch`, `tags`, `by-tag` and `search` segments are reserved by `GET /Memories/summaries`,
`GET /Memories/batch`, `GET /Memories/tags`, `GET /Memories/by-tag/{tag}` and
`GET /Memories/search`, so none of them can be used as a memory identifier. `by-tag`, `summaries`
and `search` also head the `GET /Memories/by-tag/{tag}`, `GET /Memories/summaries/by-tag/{tag}`,
`GET /Memories/summaries/search` and `GET /Memories/search` actions. Memory identifiers are GUIDs, so
this reservation is not restrictive in practice. As further literal collection actions are added,
their segments become reserved in the same way.

## Pagination and Filtering

`GET /Memories` returns a budget-safe page ordered by `updatedDateTime` descending, then
`createdDateTime` descending. The optional `page` (default `1`) and `pageSize` (default
`limitsSettings.defaultPageSize`, `50`) query parameters select a page; `pageSize` must be between
`1` and `limitsSettings.maxPageSize` (default `200`). Pages stop at
`limitsSettings.maxFullMemoryPageCharacters` (default `21,000`) before the record-count ceiling when
necessary. The service validates that each configured content limit fits inside this budget.

The response retains `count` for the number of records in the current page and also includes
`page`, `pageSize`, `totalCount`, `totalPages`, `hasMore` and `nextPage`. Continue requesting
`nextPage` while `hasMore` is `true`. A page beyond the last page returns an empty collection with
its totals. The character budgets keep collection responses below the configured
`maxResponseCharacters` (default `24,000`), which avoids truncation by ChatGPT's response budget.

Pagination is implemented in the service so direct callers and future collection endpoints use the
same ordering and budget rules. Tag filtering reuses those rules: `GET /Memories/by-tag/{tag}` and
`GET /Memories/summaries/by-tag/{tag}` page

Regular-expression search reuses those rules too: `GET /Memories/search` and
`GET /Memories/summaries/search` match with case-insensitive, culture-invariant semantics and the
configurable `searchTimeoutMilliseconds` (default `200` ms), bound the pattern by
`maxSearchPatternLength` (default `256`), and page the matching records with the full-memory and
summary budgets respectively. Full search matches content, summary or tags; summary search matches
only summary and tags. Matching is a full scan of the store and is bounded by the match timeout, not
by an index. the matching records with the same metadata, budgets and
originally requested `page` and `pageSize`.

## Legacy Summary Backfill

Records created before summaries were introduced carry an empty summary. To backfill them without
rewriting the store out of band:

1. Call `GET /Memories/summaries` and follow `nextPage` until `hasMore` is `false`.
2. For each record whose `summary` is empty, generate a concise summary and call `PUT /Memories`
   with that record's `id`, its existing `content`, `source` and `confidence`, and the new `summary`.
3. Re-read `GET /Memories/summaries` to confirm coverage.

Updates preserve each record's original creation timestamp and refresh its revision timestamp, so a
backfill is visible in revision ordering.