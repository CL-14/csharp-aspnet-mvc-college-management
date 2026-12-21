using System.Net;

namespace VgcCollege.Tests.Integration;

/// <summary>
/// Business rules enforced on the server when forms are submitted. Each test
/// posts the form exactly as a browser would (with the anti-forgery token) and
/// then checks the database to see what was actually stored.
/// </summary>
public class BusinessRuleTests : IClassFixture<CollegeAppFactory>
{
    private readonly CollegeAppFactory _app;

    public BusinessRuleTests(CollegeAppFactory app) => _app = app;

    [Fact]
    public async Task Admin_CannotEnrolAStudentTwiceInTheSameCourse()
    {
        var existing = _app.Query(db => db.CourseEnrolments.First());
        var countBefore = _app.Query(db => db.CourseEnrolments.Count());
        var client = await _app.LoginAsAdminAsync();
        var token = await client.GetAntiforgeryTokenAsync("/Admin/CreateEnrolment");

        var response = await client.PostFormAsync("/Admin/CreateEnrolment", token, new()
        {
            ["StudentProfileId"] = existing.StudentProfileId.ToString(),
            ["CourseId"] = existing.CourseId.ToString(),
            ["EnrolDate"] = "2025-09-01",
            ["Status"] = "Active"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // form shown again with an error
        Assert.Contains("already enrolled", await response.Content.ReadAsStringAsync());
        Assert.Equal(countBefore, _app.Query(db => db.CourseEnrolments.Count()));
    }

    [Fact]
    public async Task Admin_CannotSetAnEnrolmentStatusOutsideTheAllowedList()
    {
        var enrolment = _app.Query(db => db.CourseEnrolments.First());
        var client = await _app.LoginAsAdminAsync();
        var token = await client.GetAntiforgeryTokenAsync("/Admin/CreateEnrolment");

        var response = await client.PostFormAsync("/Admin/UpdateEnrolmentStatus", token, new()
        {
            ["id"] = enrolment.Id.ToString(),
            ["status"] = "Expelled<script>"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(enrolment.Status, _app.Query(db => db.CourseEnrolments.Find(enrolment.Id)!.Status));
    }

    [Fact]
    public async Task Faculty_CannotSaveAScoreAboveTheAssignmentMaximum()
    {
        // An assignment in faculty1's course, and an enrolled student with no result for it yet
        var (assignmentId, maxScore, studentId) = _app.Query(db =>
        {
            var assignment = db.Assignments.First(a => a.Course.Name == "Software Development"
                                                    && !a.Results.Any());
            var student = db.CourseEnrolments.First(e => e.CourseId == assignment.CourseId);
            return (assignment.Id, assignment.MaxScore, student.StudentProfileId);
        });
        var countBefore = _app.Query(db => db.AssignmentResults.Count());
        var client = await _app.LoginAsFacultyAsync(1);
        var token = await client.GetAntiforgeryTokenAsync("/Faculty/AddResult");

        var response = await client.PostFormAsync("/Faculty/AddResult", token, new()
        {
            ["AssignmentId"] = assignmentId.ToString(),
            ["StudentProfileId"] = studentId.ToString(),
            ["Score"] = (maxScore + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // form shown again with an error
        Assert.Contains("cannot exceed", await response.Content.ReadAsStringAsync());
        Assert.Equal(countBefore, _app.Query(db => db.AssignmentResults.Count()));
    }

    [Fact]
    public async Task Faculty_RecordingAttendanceForTheSameWeekTwice_UpdatesInsteadOfDuplicating()
    {
        var enrolmentId = _app.Query(db =>
            db.CourseEnrolments.First(e => e.Course.Name == "Software Development").Id);
        var client = await _app.LoginAsFacultyAsync(1);
        var token = await client.GetAntiforgeryTokenAsync($"/Faculty/Attendance?enrolmentId={enrolmentId}");

        foreach (var present in new[] { "true", "false" })
        {
            var response = await client.PostFormAsync("/Faculty/AddAttendance", token, new()
            {
                ["enrolmentId"] = enrolmentId.ToString(),
                ["weekNumber"] = "1",
                ["sessionDate"] = "2025-09-01",
                ["present"] = present
            });
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        var week1 = _app.Query(db => db.AttendanceRecords
            .Where(a => a.CourseEnrolmentId == enrolmentId && a.WeekNumber == 1)
            .ToList());
        var record = Assert.Single(week1);
        Assert.False(record.Present); // the second submission won
    }
}
