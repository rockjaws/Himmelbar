using Himmelbar.Logic.Services;
using Himmelbar.Logic.Tests.Fakes;

namespace Himmelbar.Logic.Tests.Services;

/// <summary>Tests of the temporary SMS login codes.</summary>
public class LoginCodeServiceTests
{
    private const string Phone = "+4512345678";
    private readonly FakeSmsSender _smsSender = new();
    private readonly ManualTimeProvider _clock = new();
    private readonly LoginCodeService _service;

    public LoginCodeServiceTests()
    {
        _service = new LoginCodeService(_smsSender, _clock);
    }

    [Fact]
    public void SendCode_SendsFiveDigitCodeBySms()
    {
        var code = _service.SendCode(Phone);

        Assert.Matches("^[0-9]{5}$", code);
        var sms = Assert.Single(_smsSender.SentMessages);
        Assert.Equal(Phone, sms.PhoneNumber);
        Assert.Contains(code, sms.Message);
    }

    [Fact]
    public void VerifyCode_CorrectCode_WorksOnlyOnce()
    {
        var code = _service.SendCode(Phone);

        Assert.True(_service.VerifyCode(Phone, code));
        Assert.False(_service.VerifyCode(Phone, code));
    }

    [Fact]
    public void VerifyCode_WrongNumberOrCode_Fails()
    {
        var code = _service.SendCode(Phone);

        Assert.False(_service.VerifyCode("+4587654321", code));
        Assert.False(_service.VerifyCode(Phone, code == "00000" ? "11111" : "00000"));
    }

    [Fact]
    public void VerifyCode_Expired_Fails()
    {
        var code = _service.SendCode(Phone);

        _clock.Advance(LoginCodeService.CodeLifetime + TimeSpan.FromSeconds(1));

        Assert.False(_service.VerifyCode(Phone, code));
    }

    [Fact]
    public void VerifyCode_TooManyWrongAttempts_BlocksEvenTheRightCode()
    {
        var code = _service.SendCode(Phone);
        var wrongCode = code == "00000" ? "11111" : "00000";

        for (var i = 0; i < LoginCodeService.MaxAttempts; i++)
        {
            Assert.False(_service.VerifyCode(Phone, wrongCode));
        }

        Assert.False(_service.VerifyCode(Phone, code));
    }

    [Fact]
    public void SendCode_Again_InvalidatesPreviousCode()
    {
        var firstCode = _service.SendCode(Phone);
        var secondCode = _service.SendCode(Phone);

        if (firstCode != secondCode)
        {
            Assert.False(_service.VerifyCode(Phone, firstCode));
        }

        Assert.True(_service.VerifyCode(Phone, secondCode));
    }
}
