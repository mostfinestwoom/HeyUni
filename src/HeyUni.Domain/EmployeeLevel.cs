namespace HeyUni.Domain;

/// <summary>Nivel I a V dentro de una comunidad, según los votos netos recibidos en ella.</summary>
public static class EmployeeLevel
{
    private static readonly long[] Thresholds = [3, 10, 25, 50];

    public static int From(long energy) => 1 + Thresholds.Count(threshold => energy >= threshold);
}
