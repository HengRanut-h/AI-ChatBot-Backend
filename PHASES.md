# Expanded AiChatbot Backend Roadmap

The original specification has Phases 1–9. This project uses a more detailed roadmap so each backend concern can be built and integrated cleanly.

```text
Phase 1  Solution foundation
Phase 2  Domain foundation
Phase 3  Persistence and MySQL
Phase 4  Identity and users
Phase 5  Roles and permissions
Phase 6  JWT authentication and refresh tokens
Phase 7  Conversations
Phase 8  Messages and attachments

UI INTEGRATION POINT

Phase 9  Testing and deployment — intentionally postponed

Phase 10 AI provider abstraction
Phase 11 Chat generation
Phase 12 SignalR streaming
Phase 13 Conversation context and usage tracking
Phase 14 AI model management
Phase 15 Model artifact chunk storage
Phase 16 Model runtime integration
Phase 17 System prompt management
Phase 18 Knowledge-base management
Phase 19 Document processing
Phase 20 Embedding abstraction
Phase 21 Similarity search
Phase 22 Retrieval-Augmented Generation
Phase 23 Training dataset management
Phase 24 Training job management
Phase 25 Background workers
Phase 26 Notifications
Phase 27 Message feedback
Phase 28 Usage analytics
Phase 29 Audit logging
Phase 30 System logging
Phase 31 Feature flags
Phase 32 System settings
Phase 33 Admin user management
Phase 34 Admin analytics
Phase 35 Search/filter/sort/pagination
Phase 36 File security and hashing
Phase 37 API security hardening
Phase 38 Rate limiting
Phase 39 Health monitoring
Phase 40 Caching extension point
Phase 41 Localization extension point
Phase 42 Email delivery extension point
Phase 43 Session management
Phase 44 Account security
Phase 45 Swagger/OpenAPI documentation
Phase 46 Performance optimization
Phase 47 Data maintenance
Phase 48 Backup/recovery — later with Phase 9 deployment work
Phase 49 Angular end-to-end integration
Phase 50 Production release — later with Phase 9 deployment work
```

Most functional backend foundations for Phases 1–8 and 10–45 are represented in this source tree. Phase 9 deployment/test infrastructure is deliberately excluded until the Angular UI is integrated.
