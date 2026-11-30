using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Domain.Tests.Common;

public class ErrorTests
{
    #region Factory tests

    // Each factory sets the type that later decides the HTTP status (422, 404, 409, 403).
    [Fact]
    public void Factories_SetMatchingErrorType()
    {
        Assert.Equal(ErrorType.Validation, Error.Validation("A.B", "x").Type);
        Assert.Equal(ErrorType.BusinessRule, Error.BusinessRule("A.B", "x").Type);
        Assert.Equal(ErrorType.NotFound, Error.NotFound("A.B", "x").Type);
        Assert.Equal(ErrorType.Conflict, Error.Conflict("A.B", "x").Type);
        Assert.Equal(ErrorType.Forbidden, Error.Forbidden("A.B", "x").Type);
    }

    [Theory]
    [InlineData("", "Description")]
    [InlineData("Code", " ")]
    public void Factories_BlankCodeOrDescription_Throw(string code, string description)
    {
        Assert.ThrowsAny<ArgumentException>(() => Error.Validation(code, description));
    }

    [Fact]
    public void Errors_WithSameValues_AreEqual()
    {
        Assert.Equal(Error.NotFound("A.B", "x"), Error.NotFound("A.B", "x"));
        Assert.NotEqual(Error.NotFound("A.B", "x"), Error.Conflict("A.B", "x"));
    }

    #endregion

    #region ForField tests

    // Spec 10.4: errors are grouped by input field, so an error can carry the field it is about.
    [Fact]
    public void ForField_ReturnsCopyWithFieldAndSameValues()
    {
        var error = Error.Validation("Claim.LossDate.InFuture", "Loss date cannot be in the future.");

        var withField = error.ForField("LossDate");

        Assert.Equal("LossDate", withField.Field);
        Assert.Equal(error.Code, withField.Code);
        Assert.Equal(error.Description, withField.Description);
        Assert.Equal(error.Type, withField.Type);
        Assert.Null(error.Field);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ForField_BlankField_Throws(string field)
    {
        Assert.ThrowsAny<ArgumentException>(() => Error.Validation("A.B", "x").ForField(field));
    }

    #endregion
}
