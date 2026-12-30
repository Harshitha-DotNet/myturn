# 1. One app, not many services

**Decision.** One ASP.NET Core program serves the API, the live updates, the questions and the Angular files. The rules live in a separate project, [MyTurn.Core](../../src/MyTurn.Core), that references nothing.

**Why.** A clinic has a few dozen people waiting. One program is easy to run, and calling the next person is one transaction in one database. Because pages and API share one address, login can use a simple cookie.

**What it costs.** Everything is deployed together, and a crash stops everything. If questions became slow or popular, they would be the first part to move out, because nothing else depends on them.
