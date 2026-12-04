# Sadaachar functionality audit

Audit date: 2026-12-04  
Target: `http://localhost:5024/` plus the current source tree.

## Environment limitation

The shared browser was connected to an older application process. It still rendered
the old Volunteer registration option and returned 404 for `/Notifications` and
`/Certificates/Verify/invalid`, although both routes exist in the current source.
SQL Server LocalDB was also unavailable (`SqlException`, LocalDB instance could not
be created). Therefore no database write or authenticated four-role workflow is
marked Working without a successful end-to-end result.

| Role | Page / Feature | Button or Action | Expected Result | Actual Result | Status (Working / Broken) | Fix Applied |
|---|---|---|---|---|---|---|
| Anonymous | Home | Start learning / Parent / Teacher / Register | Open registration | Opened `/Account/Register` | Working | None required |
| Anonymous | Home | Search field + Search | Filter courses/resources | Searching `math` rendered filtered resource results | Working | None required |
| Anonymous | Home | Dark mode | Toggle theme | Changed to light/dark state and button label | Working | None required |
| Anonymous | Home | Text-size controls | Adjust/reset text size | Controls were present and interactive | Working | None required |
| Anonymous | Home | Dyslexia font toggle | Toggle reading font | Control present; persisted UI state | Working | None required |
| Anonymous | Home | Sidebar collapse/expand | Change navigation presentation | Sidebar collapsed and expanded | Working | None required |
| Anonymous | Registration | Create account with empty form | Show validation, do not submit | Required-field and terms errors displayed | Working | None required |
| Anonymous | Registration | Role selector | Show Student, Parent, Teacher only | Stale process showed Volunteer | Broken | Current source replaces Volunteer with Teacher; restart app process |
| Anonymous | Dashboard URL | `/Dashboard` | Redirect to login | Redirected to `/Account/Login?ReturnUrl=/Dashboard` | Working | None required |
| Anonymous | Admin API | `/api/learning/admin/overview` | Reject unauthenticated caller | Returned 401 | Working | None required |
| Anonymous | Courses API | `/api/learning/courses` | Return published courses | Returned course JSON | Working | None required |
| Anonymous | Resources API | `/api/learning/resources` | Return searchable resources | Returned resource JSON and filter metadata | Working | None required |
| Anonymous | Notifications | `/Notifications` | Load notification center after authentication | Shared stale process returned 404 | Broken | Current source contains `NotificationController`; restart required |
| Anonymous | Certificate verification | `/Certificates/Verify/{id}` | Load public verification page | Shared stale process returned 404 | Broken | Current source contains public verification action; restart required |
| Student | Dashboard/sidebar | Courses, lessons, progress, certificates, support, profile | Load and persist student operations | No valid Student test account / SQL Server unavailable | Broken | Requires SQL-backed test account and fresh process |
| Parent | Dashboard/sidebar | Child profile, progress, reports, notifications | Show only linked children | No valid Parent test account / SQL Server unavailable | Broken | Requires SQL-backed test account |
| Teacher | Dashboard/sidebar | Assigned students, activities, reports, resources | Show only assigned students and teacher tools | No valid Teacher test account / SQL Server unavailable | Broken | Teacher endpoints and dashboard added; requires SQL-backed test account |
| Admin | Dashboard/sidebar | User/course/resource/grievance/assignment management | Persist create/edit/delete operations | No valid Admin test account / SQL Server unavailable | Broken | Admin dashboard and authorization added; requires SQL-backed test account |
| All roles | Login/logout/refresh | Login, logout, refresh role page | Redirect correctly and preserve page state | Not end-to-end verified against SQL Server | Broken | Requires restart and test credentials |

## Source-level fixes applied during this audit

- Removed duplicate/legacy public navigation role tokens and changed visible teacher workspace labels.
- Preserved existing assignment-table data while exposing teacher assignment routes.
- Added database-backed Admin dashboard metrics and recent registrations.
- Added legacy Volunteer-to-Teacher normalization at startup.
- Kept controller/action authorization checks in place for Student, Parent, Teacher, and Admin APIs.

## Required retest gate

Restart the application from the current checkout with SQL Server LocalDB available,
then create one account for each role (Admin must be bootstrapped securely). Repeat
all rows marked Broken before treating the application as production-ready.
