namespace AIChatko.Chat;

/// <summary>Everything that differs between AI products. It never changes what an AI may see or do.</summary>
public static class Products
{
    public static int BatchSize(this Product product) => product == Product.Ollama ? 20 : 50;
}
