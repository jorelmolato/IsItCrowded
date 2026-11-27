using Azure.Security.KeyVault.Secrets;

public static class KeyVaultConfiguration
{
    public static async Task LoadAsync(ConfigurationManager configuration, SecretClient client)
    {
        var googleKey = (await client.GetSecretAsync("GooglePlaces--ApiKey")).Value.Value;
        var bestTimeKey = (await client.GetSecretAsync("BestTime--PublicKey")).Value.Value;

        if (string.IsNullOrWhiteSpace(googleKey) || string.IsNullOrWhiteSpace(bestTimeKey))
            throw new InvalidOperationException("The GooglePlaces--ApiKey and BestTime--PublicKey Key Vault secrets must both contain values.");

        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GooglePlaces:ApiKey"] = googleKey,
            ["BestTime:PublicKey"] = bestTimeKey
        });
    }
}
