# AiChatbot API Endpoints

Base URL in development:

```text
http://localhost:5000/api/v1
```

## Authentication

```text
POST   /auth/register
POST   /auth/login
POST   /auth/refresh-token
POST   /auth/logout
POST   /auth/logout-all
POST   /auth/forgot-password
POST   /auth/reset-password
POST   /auth/request-email-verification
POST   /auth/verify-email
POST   /auth/change-password
GET    /auth/me
GET    /auth/sessions
DELETE /auth/sessions/{sessionId}
```

## Conversations

```text
GET    /conversations
GET    /conversations/{id}
POST   /conversations
PUT    /conversations/{id}
DELETE /conversations/{id}
PATCH  /conversations/{id}/pin
PATCH  /conversations/{id}/archive
POST   /conversations/{id}/share
DELETE /conversations/{id}/share
GET    /conversations/shared/{shareToken}
GET    /conversations/{id}/export
```

## Messages and attachments

```text
GET    /conversations/{conversationId}/messages
POST   /conversations/{conversationId}/messages
PUT    /messages/{id}
DELETE /messages/{id}
POST   /messages/{id}/regenerate
POST   /messages/{id}/stop
POST   /messages/{id}/feedback
GET    /messages/{id}/attachments
POST   /messages/{id}/attachments
GET    /attachments/{attachmentId}/download
```

## AI

```text
POST /ai/generate
SignalR /chat-hub
```

## Models

```text
GET    /models
GET    /models/{id}
POST   /models
PUT    /models/{id}
DELETE /models/{id}
PATCH  /models/{id}/activate
PATCH  /models/{id}/deactivate
PATCH  /models/{id}/set-default
GET    /models/{id}/versions
POST   /models/{id}/versions
```

## Model configurations

```text
GET    /models/{modelId}/configurations
GET    /models/{modelId}/configurations/{id}
POST   /models/{modelId}/configurations
PUT    /models/{modelId}/configurations/{id}
PATCH  /models/{modelId}/configurations/{id}/set-default
DELETE /models/{modelId}/configurations/{id}
```

## Model artifacts

```text
POST   /model-artifacts/start-upload
POST   /model-artifacts/{artifactId}/chunks
POST   /model-artifacts/{artifactId}/complete
GET    /model-artifacts/{artifactId}/status
GET    /model-artifacts/{artifactId}/download
DELETE /model-artifacts/{artifactId}
```

## Knowledge bases

```text
GET    /knowledge-bases
GET    /knowledge-bases/{id}
POST   /knowledge-bases
PUT    /knowledge-bases/{id}
DELETE /knowledge-bases/{id}
GET    /knowledge-bases/{id}/documents
POST   /knowledge-bases/{id}/documents
POST   /knowledge-bases/{id}/search
GET    /documents/{id}
GET    /documents/{id}/download
DELETE /documents/{id}
POST   /documents/{id}/reprocess
```

## Training

```text
GET    /training-datasets
GET    /training-datasets/{id}
POST   /training-datasets
GET    /training-datasets/{id}/examples
DELETE /training-datasets/{id}
GET    /training-jobs
GET    /training-jobs/{id}
POST   /training-jobs
POST   /training-jobs/{id}/cancel
POST   /training-jobs/{id}/retry
GET    /training-jobs/{id}/logs
```

## Profile and notifications

```text
GET   /profile
PUT   /profile
GET   /notifications
PATCH /notifications/{id}/read
PATCH /notifications/read-all
```

## Administration

```text
GET   /admin/dashboard
GET   /admin/users
GET   /admin/users/{id}
PATCH /admin/users/{id}/status
PUT   /admin/users/{id}/roles
GET   /admin/roles
POST  /admin/roles
PUT   /admin/roles/{id}
DELETE /admin/roles/{id}
GET   /admin/permissions
GET   /admin/feature-flags
PUT   /admin/feature-flags/{id}
GET   /admin/settings
PUT   /admin/settings
GET   /admin/feedback
PUT   /admin/feedback/{id}
GET   /admin/usage
GET   /admin/audit-logs
GET   /admin/system-logs
```

## System prompts

```text
GET    /admin/prompts
GET    /admin/prompts/{id}
POST   /admin/prompts
PUT    /admin/prompts/{id}
PATCH  /admin/prompts/{id}/set-default
PATCH  /admin/prompts/{id}/active
DELETE /admin/prompts/{id}
```

## Health

```text
GET /health
GET /health/live
GET /health/ready
```
