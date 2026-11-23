using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Domain.Tests.Claims;

public class ContactInfoTests
{
    #region Constructor tests

    // Spec 9.3: Email and Phone are optional; blanks are stored as no value.
    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("   ", " ")]
    public void Constructor_BlankValues_StoredAsNull(string? email, string? phone)
    {
        var contact = new ContactInfo(email, phone);

        Assert.Null(contact.Email);
        Assert.Null(contact.Phone);
    }

    [Fact]
    public void Constructor_Values_AreTrimmed()
    {
        var contact = new ContactInfo("  jane@example.com ", " +1 555 0100 ");

        Assert.Equal("jane@example.com", contact.Email);
        Assert.Equal("+1 555 0100", contact.Phone);
    }

    [Fact]
    public void Constructor_SameValues_AreEqual()
    {
        Assert.Equal(new ContactInfo("a@b.com", "1"), new ContactInfo("a@b.com", "1"));
    }

    #endregion
}
