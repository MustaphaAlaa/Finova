using BankStatementParser.Models;
using FsCheck;
using FsCheck.Xunit;

namespace BankStatementParser.Tests;

public sealed class MoneyTests
{
    [Fact]
    public void AddAndSubtract_PreserveCurrencyAndAmount()
    {
        var money = new Money(10.25m, Currency.USD);

        Assert.Equal(new Money(13.50m, Currency.USD), money.Add(3.25m));
        Assert.Equal(new Money(7m, Currency.USD), money.Subtract(3.25m));
    }

    [Fact]
    public void ArithmeticWithDifferentCurrencies_ThrowsInvalidOperationException()
    {
        var dollars = new Money(10m, Currency.USD);
        var pounds = new Money(10m, Currency.GBP);

        Assert.Throws<InvalidOperationException>(() => _ = dollars + pounds);
        Assert.Throws<InvalidOperationException>(() => _ = dollars - pounds);
    }

    [Fact]
    public void NegativeAddOrSubtractAmount_ThrowsArgumentOutOfRangeException()
    {
        var money = new Money(10m, Currency.EUR);

        Assert.Throws<ArgumentOutOfRangeException>(() => money.Add(-0.01m));
        Assert.Throws<ArgumentOutOfRangeException>(() => money.Subtract(-0.01m));
    }

    [Fact]
    public void DivideByZero_ThrowsDivideByZeroException() =>
        Assert.Throws<DivideByZeroException>(() => _ = new Money(1m, Currency.CAD) / 0m);

    [Property]
    public bool AddingZeroPreservesEveryGeneratedCentAmount(int cents)
    {
        var normalizedCents = (int)((uint)cents % 200_000_001) - 100_000_000;
        var amount = normalizedCents / 100m;
        var money = new Money(amount, Currency.AUD);

        return money.Add(0m) == money && money.Subtract(0m) == money;
    }

    [Property]
    public bool AdditionOfCentAmountsIsCommutative(int firstCents, int secondCents)
    {
        var first = new Money((uint)firstCents % 100_000_000 / 100m, Currency.JPY);
        var second = new Money((uint)secondCents % 100_000_000 / 100m, Currency.JPY);

        return first + second == second + first;
    }
}
