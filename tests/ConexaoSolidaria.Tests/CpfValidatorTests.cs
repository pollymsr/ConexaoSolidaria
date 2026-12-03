using ConexaoSolidaria.Shared.Validation;

namespace ConexaoSolidaria.Tests;

public class CpfValidatorTests
{
    [Theory]
    [InlineData("52998224725")]
    [InlineData("529.982.247-25")]
    [InlineData("11144477735")]
    [InlineData("111.444.777-35")]
    public void IsValid_WithValidCpf_ShouldReturnTrue(string cpf)
    {
        Assert.True(CpfValidator.IsValid(cpf));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("11111111111")]
    [InlineData("000.000.000-00")]
    [InlineData("52998224726")]
    [InlineData("abc.def.ghi-jk")]
    public void IsValid_WithInvalidCpf_ShouldReturnFalse(string cpf)
    {
        Assert.False(CpfValidator.IsValid(cpf));
    }

    [Fact]
    public void Format_ShouldReturnMaskedCpf()
    {
        var formatted = CpfValidator.Format("52998224725");
        Assert.Equal("529.982.247-25", formatted);
    }
}
