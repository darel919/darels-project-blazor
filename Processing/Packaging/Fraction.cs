namespace dpOnDotnet.Processing.Packaging;

internal readonly record struct Fraction(int Num, int Den)
{
    public double Value => (double)Num / Den;

    public string Text => $"{Num}/{Den}";
}
