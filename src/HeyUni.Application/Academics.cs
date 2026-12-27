using HeyUni.Domain;

namespace HeyUni.Application;

/// <summary>ProgressPercent es null cuando la materia no tiene actividades obligatorias: no es lo mismo que 0 %.</summary>
public sealed record Subject(Guid OfferingId, string Code, string Name, string TermCode, string SectionCode,
    long RequiredCount, long CompletedCount, decimal? ProgressPercent);
public sealed record SubjectActivity(Guid ActivityId, string Code, string Name, bool Required, bool Completed);
public sealed record SubjectDetail(Subject Subject, IReadOnlyList<SubjectActivity> Activities);
public sealed record Merit(string Kind, string Title, string? SubjectName, long Points, DateTime AwardedAt);
public sealed record StoreItem(Guid Id, string Sku, string Name, long PointsPrice, int Stock);
public sealed record Coupon(Guid Id, string ItemName, long PointsCharged, DateTime CreatedAt);
public sealed record Store(long Balance, IReadOnlyList<StoreItem> Items, IReadOnlyList<Coupon> Coupons);
public sealed record AcademicIdentity(string UniversityName);

/// <summary>ExpectedPoints es el precio que vio la persona: si cambió, el canje se rechaza en vez de cobrar otro.</summary>
public sealed record Redemption(Guid ItemId, Guid IdempotencyKey, long ExpectedPoints);

/// <summary>Estudiante verificado. Solo se obtiene de una sesión cuya cuenta está vinculada a una universidad.</summary>
public sealed record Student(Guid UniversityId, Guid StudentId)
{
    public static Student From(Actor actor) => actor is { UniversityId: { } university, StudentId: { } student }
        ? new(university, student)
        : throw new HeyUniException(FailureKind.Forbidden, "academic_link_required");
}

/// <summary>Lecturas bajo Row Level Security: la base filtra por estudiante aunque una consulta olvide hacerlo.</summary>
public interface IAcademicStore
{
    Task<AcademicIdentity> Identity(Student student, CancellationToken ct);
    Task<List<Subject>> Library(Student student, CancellationToken ct);
    Task<SubjectDetail> Detail(Student student, Guid offering, CancellationToken ct);
    Task<List<Merit>> Merits(Student student, CancellationToken ct);
    Task<Store> Store(Student student, CancellationToken ct);
    Task<Coupon> Redeem(Student student, Redemption redemption, CancellationToken ct);
}
