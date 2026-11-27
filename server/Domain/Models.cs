namespace IsItCrowded.Domain;

public record Place(string Id, string Name, string Address, string Category, string Source, string? MapsUrl = null);
public record PlaceSearch(string Source, Place[] Places);
public record Forecast(string Source, int?[]? Hours, string? UpdatedAt);
public record Report(string Level, string CreatedAt);
