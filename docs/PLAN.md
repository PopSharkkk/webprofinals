# TeamUp (Finals)

Hackathon and competition teammate finder for students (hackathons, Gemastik, PKM, course projects).

## Work split

- **Wistara Banyu Kayana (Backend):** `Domain/`, `Data/`, `Services/`, `Controllers/`, `tests/`
- **Rinaltra Nabasa Simanungkalit (Frontend):** `Views/`, `Styles/`, `wwwroot/`, `package.json`
- **Shared contract:** `ViewModels/` (agree on properties before building a feature)

## Planned features

**Authentication**

- [ ] Register, login, logout (ASP.NET Core Identity + cookies)

**Core CRUD**

- [ ] Student skill profiles (bio, skills/tags, portfolio links)
- [ ] Competition / project posts (create, list, filter, edit, close/delete)
- [ ] Open roles per post (add, edit, slot tracking, delete)
- [ ] Join requests (apply to a role, accept/reject/withdraw)
- [ ] Bookmarks (save/unsave posts)

## Todo

- [x] Project scaffold, tooling, CI, Docker
- [ ] Design CDM and PDM in RedGate, export diagrams + SQL to `docs/`
- [ ] Lock in EF Core entities and initial schema migration
- [ ] Feature implementation and integration tests
- [ ] Responsive check (phone, tablet, laptop)
- [ ] Deploy
- [ ] Report
