namespace VgcCollege.Tests.Unit;

/// <summary>
/// Pure domain logic: grade letters and percentage calculations on the models.
/// No database or web host needed.
/// </summary>
public class GradeCalculationTests
{
    [Theory]
    [InlineData(90,  100, "A")]
    [InlineData(85,  100, "A")]
    [InlineData(75,  100, "B")]
    [InlineData(70,  100, "B")]
    [InlineData(60,  100, "C")]
    [InlineData(55,  100, "C")]
    [InlineData(45,  100, "D")]
    [InlineData(40,  100, "D")]
    [InlineData(39,  100, "F")]
    [InlineData(0,   100, "F")]
    public void CalculateGrade_ReturnsCorrectLetter(decimal score, decimal max, string expected)
    {
        // Arrange + Act
        var grade = ExamResult.CalculateGrade(score, max);

        // Assert
        Assert.Equal(expected, grade);
    }

    [Fact]
    public void CalculateGrade_WhenMaxScoreIsZero_ReturnsF()
    {
        var grade = ExamResult.CalculateGrade(50, 0);
        Assert.Equal("F", grade);
    }

    [Fact]
    public void AssignmentResult_Percentage_CalculatesCorrectly()
    {
        // Arrange
        var assignment = new Assignment { MaxScore = 80 };
        var result = new AssignmentResult { Score = 60, Assignment = assignment };

        // Act
        var pct = result.Percentage;

        // Assert – 60/80 = 75%
        Assert.Equal(75.0m, pct);
    }

    [Fact]
    public void ExamResult_Percentage_CalculatesCorrectly()
    {
        // Arrange
        var exam = new Exam { MaxScore = 100 };
        var result = new ExamResult { Score = 72, Exam = exam };

        // Act + Assert
        Assert.Equal(72.0m, result.Percentage);
    }
}
