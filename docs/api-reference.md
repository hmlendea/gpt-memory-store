# API Reference

This document provides detailed reference for the GPT Memory Store REST API.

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
  "source": "string",
  "confidence": 0.95
}
```

**Request Fields**

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| content | string | Yes | Free-text memory content; maximum from `limitsSettings.maxContentLength` (default 20,000) |
| summary | string | No | Optional summary; defaults to empty; maximum from `limitsSettings.maxSummaryLength` (default 512) |
| source | string | Yes | Free-text source identifier |
| confidence | decimal | Yes | Confidence value (0.0 to 1.0) |
| id | string | No | Ignored if provided; server generates a new GUID |

**Response**

Returns NuciAPI success response (200 OK) with no body. The created memory's identifier is not returned in the response.

**Example**
```bash
curl -X POST "http://127.0.0.1:5081/Memories" \
  -H "Authorization: Bearer ${GPT_MEMORY_STORE_API_KEY}" \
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
| 400 Bad Request | Malformed JSON or content/summary exceeds the configured write-time limit |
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
| source | string | Free text | No (empty allowed) |
| confidence | decimal | 0.0 to 1.0 | No |

### Timestamp Format

All timestamps use format: `yyyy-MM-ddTHH:mm:ss.fffffffK` (e.g., `2024-01-15T10:30:00.0000000+00:00`)

---

## Rate Limiting

No rate limiting is implemented by the application. Deployments should implement rate limiting at the reverse proxy or infrastructure level if required.

---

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
same ordering and budget rules. Filtering endpoints are documented separately as they are added.