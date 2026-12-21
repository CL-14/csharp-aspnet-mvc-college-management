using System.Net;

namespace VgcCollege.Tests.Integration;

/// <summary>
/// Who can see what. Every test logs in as a seeded user and requests real URLs,
/// so the [Authorize] attributes, the ownership checks inside the controllers and
/// the views are all exercised together.
///
/// Seed data used (see DbSeeder):
///   faculty1 – Tutor on Software Development, Lecturer on Data Science and Cybersecurity
///   faculty2 – teaches three courses with no enrolled students
///   student1 – enrolled in Software Development; Semester 2 Exam result is NOT released
///   student4 – enrolled in Data Science only
/// </summary>
public class AccessControlTests : IClassFixture<CollegeAppFactory>
{
    private readonly CollegeAppFactory _app;

    public AccessControlTests(CollegeAppFactory app) => _app = app;

    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Faculty")]
    [InlineData("/Student")]
    public async Task AnonymousUser_IsSentToLogin(string url)
    {
        var response = await _app.CreateAnonymousClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Student_CannotOpenAdminArea()
    {
        var client = await _app.LoginAsStudentAsync(1);

        var response = await client.GetAsync("/Admin");

        Assert.True(response.IsAccessDenied());
    }

    [Fact]
    public async Task Student_SeesReleasedScore_ButNeverUnreleasedScore()
    {
        var (released, unreleased) = _app.Query(db =>
        {
            var results = db.ExamResults
                .Where(r => r.StudentProfile.IdentityUser.Email == "student1@vgc.ie")
                .Select(r => new { r.Score, r.Exam.ResultsReleased })
                .ToList();
            return (results.Single(r => r.ResultsReleased).Score,
                    results.Single(r => !r.ResultsReleased).Score);
        });
        var client = await _app.LoginAsStudentAsync(1);

        var html = await client.GetStringAsync("/Student/ExamResults");

        Assert.Contains("Semester 2 Exam", html);           // the exam is listed...
        Assert.DoesNotContain(unreleased.ToString(), html); // ...but its score is not in the HTML at all
        Assert.Contains(released.ToString(), html);
    }

    [Theory]
    [InlineData("Attendance")]
    [InlineData("EditResult")]
    [InlineData("CourseStudents")]
    public async Task Faculty_CannotOpenAnotherLecturersCourseData(string page)
    {
        // Records that belong to faculty1's Software Development course
        var (enrolmentId, resultId, courseId) = _app.Query(db =>
        {
            var course = db.Courses.Single(c => c.Name == "Software Development");
            return (db.CourseEnrolments.First(e => e.CourseId == course.Id).Id,
                    db.AssignmentResults.First(r => r.Assignment.CourseId == course.Id).Id,
                    course.Id);
        });
        var url = page switch
        {
            "Attendance" => $"/Faculty/Attendance?enrolmentId={enrolmentId}",
            "EditResult" => $"/Faculty/EditResult/{resultId}",
            _ => $"/Faculty/CourseStudents?courseId={courseId}"
        };

        var owner = await _app.LoginAsFacultyAsync(1);
        var outsider = await _app.LoginAsFacultyAsync(2);

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(url)).StatusCode);
        Assert.True((await outsider.GetAsync(url)).IsAccessDenied());
    }

    [Fact]
    public async Task StudentContacts_OnlyShowStudentsFromCoursesWhereFacultyIsTutor()
    {
        var client = await _app.LoginAsFacultyAsync(1);

        var html = await client.GetStringAsync("/Faculty/StudentContacts");

        // faculty1 is Tutor on Software Development (student1)...
        Assert.Contains("Kamille Baumbach", html);
        // ...but only Lecturer on Data Science (student4), so no contact details for them
        Assert.DoesNotContain("Lyda Conroy", html);
    }
}
