using Shouldly;
using Taza.Application.Features.Files;

namespace Taza.Application.Tests.Features.Files;

[Trait("Phase", "P04")]
public sealed class FileValidationTests
{
    [Fact]
    public void Validate_Jpg60Mb_Fails()
    {
        // UT-04-18
        var result = FileValidator.Validate(
            "proof.jpg",
            "image/jpeg",
            60L * 1024 * 1024,
            [0xFF, 0xD8, 0xFF, 0xE0]);

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error!.Code.ShouldBe("VALIDATION_FAILED");
    }

    [Fact]
    public void Validate_Psd150Mb_Passes()
    {
        // UT-04-19
        var result = FileValidator.Validate(
            "artwork.psd",
            "image/vnd.adobe.photoshop",
            150L * 1024 * 1024,
            "8BPS"u8);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Validate_ExeFile_Fails()
    {
        // UT-04-20
        var exeResult = FileValidator.Validate(
            "malware.exe",
            "application/x-msdownload",
            1024,
            [0x4D, 0x5A, 0x90, 0x00]);

        exeResult.IsSuccess.ShouldBeFalse();
        exeResult.Error.ShouldNotBeNull();
        exeResult.Error!.Code.ShouldBe("VALIDATION_FAILED");

        var disguisedResult = FileValidator.Validate(
            "fake-proof.jpg",
            "image/jpeg",
            1024,
            [0x4D, 0x5A, 0x90, 0x00]);

        disguisedResult.IsSuccess.ShouldBeFalse();
        disguisedResult.Error.ShouldNotBeNull();
        disguisedResult.Error!.Code.ShouldBe("VALIDATION_FAILED");
    }
}
