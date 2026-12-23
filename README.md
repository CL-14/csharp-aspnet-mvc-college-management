# VGC College: Student Management System

[![CI](https://github.com/CL-14/csharp-aspnet-mvc-college-management/actions/workflows/ci.yml/badge.svg)](https://github.com/CL-14/csharp-aspnet-mvc-college-management/actions/workflows/ci.yml)
[![Coverage report](https://img.shields.io/badge/coverage-report-blue)](https://cl-14.github.io/csharp-aspnet-mvc-college-management/)

**Live demo: [college.velvetlogic.dev](https://college.velvetlogic.dev)** (one-click sign-in as admin, faculty or student; made-up data that resets every night)

An ASP.NET Core 10 MVC application for running a multi-campus college: administrators manage branches,
courses, enrolments and exams; faculty keep gradebooks and attendance for the courses they teach; students
see their own grades, attendance and exam results once they are released.

The focus is **role-based access done on the server**: every controller is locked to a role, every faculty
query is filtered to the courses that faculty member teaches, and unreleased exam scores never leave the
server. Integration tests log in as each role and check that this holds.

Built as coursework for the BSc in Computing at Dorset College Dublin (2026), then upgraded and refactored.

![Admin dashboard](docs/screenshots/admin-dashboard.png)

| Faculty gradebook | Student exam results |
| --- | --- |
| ![Faculty gradebook](docs/screenshots/faculty-gradebook.png) | ![Student exam results, with an unreleased exam](docs/screenshots/student-exam-results.png) |
| **Exam result release (admin)** | **Login with demo accounts** |
| ![Exam result release](docs/screenshots/admin-exam-release.png) | ![Login page](docs/screenshots/login.png) |

---

## Features

| Role | Can do |
| --- | --- |
| **Administrator** | Manage branches, courses, students and faculty; assign faculty to courses (as Tutor, Lecturer or Lab Assistant); enrol students; create exams and assignments; release or lock exam results. |
| **Faculty** | See only the courses they teach; record assignment results and exam results; take weekly attendance; view student contact details **only** for courses where they are the Tutor. |
| **Student** | See their enrolments, attendance, assignment grades and exam results; edit their own contact details. Exam scores show as *Not yet available* until an admin releases them. |

## Tech stack

- **ASP.NET Core 10 MVC** with Razor views
- **ASP.NET Core Identity** with roles (Administrator, Faculty, Student)
- **Entity Framework Core 10** with **SQLite** and code-first migrations
- **Custom middleware** for global error handling, request timing and per-request logging scopes
- **xUnit** unit and integration tests (`WebApplicationFactory`)
- **GitHub Actions** CI: build, test, coverage report published to GitHub Pages

## Run it locally

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
git clone https://github.com/CL-14/csharp-aspnet-mvc-college-management.git
cd csharp-aspnet-mvc-college-management/src/VgcCollege.Web
dotnet run
```

Open the URL printed in the terminal (by default `http://localhost:5173`). On first run the app creates
`vgccollege.db` next to the project, applies the migrations and seeds the demo data.

### Demo accounts

The login page lists these too: click one to fill in the form.

| Role | Email | Password |
| --- | --- | --- |
| Administrator | `admin@vgc.ie` | `Admin1234!` |
| Faculty | `faculty1@vgc.ie`, `faculty2@vgc.ie` | `Faculty1234!` |
| Student | `student1@vgc.ie` … `student4@vgc.ie` | `Student1234!` |

The seed data also includes 3 branches, 6 courses, 5 enrolments, 4 weeks of attendance, assignments with
results, and exams with both released and provisional results, so every screen has something to show.
It is generated with a fixed random seed, so a fresh database is always the same.

To start again from scratch, delete `vgccollege.db` and run the app again.

### With Docker

```bash
docker compose up --build
```

Then open `http://localhost:8080`. The database is kept in a Docker volume.
To run it as a public demo (one-click sign-in, nightly reset, locked-down container), see
[docs/demo.md](docs/demo.md).

## Tests

```bash
dotnet test        # from the repository root
```

26 tests in two groups:

- **Unit tests** (`tests/VgcCollege.Tests/Unit`): grade letter boundaries and percentage calculations.
- **Integration tests** (`tests/VgcCollege.Tests/Integration`): the real application runs in memory
  against a throwaway SQLite database seeded with the demo data. Each test logs in through the real login
  form as an admin, faculty member or student, then requests pages or submits forms (with anti-forgery
  tokens) and checks the response and the database.

| Integration test | What it proves |
| --- | --- |
| Anonymous user is sent to login | `/Admin`, `/Faculty` and `/Student` all require sign-in. |
| Student cannot open admin area | Role attributes are enforced. |
| Student never sees an unreleased score | The provisional score is absent from the HTML, while the released one is shown. |
| Faculty cannot open another lecturer's course data | Attendance, result editing and course student lists are denied to faculty who don't teach the course. |
| Contacts only for Tutor courses | A Lecturer can't see contact details of students in that course. |
| Duplicate enrolment rejected | Enrolling a student twice re-shows the form with an error; nothing is stored. |
| Unknown enrolment status rejected | Posting a status outside the allowed list returns 400. |
| Score above maximum rejected | A result above the assignment's max score is not stored. |
| Attendance upsert | Recording the same week twice updates the record instead of duplicating it. |

## Project structure

```
├── src/VgcCollege.Web/
│   ├── Controllers/        Admin, Faculty, Student and Home controllers
│   ├── Data/               DbContext, seeder and EF Core migrations
│   ├── Middleware/         Exception handling, request timing, user logging scope
│   ├── Models/             Domain entities and ApplicationUser
│   ├── Views/              Razor views per controller
│   └── Areas/Identity/     Customised login page
├── tests/VgcCollege.Tests/
│   ├── Unit/               Domain logic tests
│   └── Integration/        WebApplicationFactory tests and helpers
└── .github/workflows/      CI: build, test, coverage to GitHub Pages
```

## Design decisions

### Authorization is enforced on the server, twice

- Each controller has `[Authorize(Roles = "...")]`, so no action is reachable with the wrong role.
- Inside `FacultyController`, every query and every form submission checks that the course belongs to the
  signed-in faculty member, and returns *Access Denied* otherwise. Hiding links in the UI alone would not
  stop someone typing another course's URL.
- Students can only ever load their own profile; the profile ID is never taken from the request.

### Exam result release

`Exam.ResultsReleased` is set by administrators. When it is false, `StudentController.ExamResults` sets the
score and grade in the view model to `null`, and the view shows *Not yet available*. The score is never sent
to the browser, so it can't be found by inspecting the page.

### Faculty contact access

Faculty assigned to a course as **Tutor** can see contact details of its students. **Lecturer** and
**Lab Assistant** assignments cannot. This is a filter in the server-side query, not a hidden column.

### Middleware pipeline

Registered in this order in `Program.cs`:

1. **`GlobalExceptionMiddleware`** is outermost, so it catches anything thrown below it. It logs the full
   exception and returns a generic error page (or JSON for API-style requests) without leaking details.
   In Development it re-throws instead, so the developer exception page still shows the stack trace.
2. **`RequestTimingMiddleware`** times each request, including authentication, and logs a warning for
   anything slower than 500 ms.
3. **`UserEnrichmentMiddleware`** runs after authentication and opens a logging scope with the user's name
   and role, so every log entry written during the request carries them. It also logs a warning when a
   request is denied, which shows attempts to reach other users' data.

### Data rules

- Deleting an enrolment deletes its attendance records; deleting a course deletes its assignments, exams
  and their results. A branch can't be deleted while it still has courses.
- Enrolment status is limited to `Active`, `Withdrawn` and `Completed`.
- Scores are rounded to two decimal places and can't exceed the assignment's or exam's maximum.

## Database migrations

Migrations live in `src/VgcCollege.Web/Data/Migrations` and are applied automatically at startup.
To rebuild the database by hand:

```bash
dotnet tool install --global dotnet-ef   # once
cd src/VgcCollege.Web
dotnet ef database drop --force
dotnet ef database update
```
