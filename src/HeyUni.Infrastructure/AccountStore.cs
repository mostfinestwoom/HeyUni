using HeyUni.Application;

namespace HeyUni.Infrastructure;

internal sealed class AccountStore(Database db) : IAccountStore
{
    public Task<Guid> Register(Registration registration, string passwordHash, byte[] recoveryHash, CancellationToken ct) =>
        db.Single<Guid>("select replica.register_member(@Login, @passwordHash, @Alias, @DeclaredUniversity, @DeclaredCareer, @recoveryHash)",
            new { registration.Login, passwordHash, registration.Alias, registration.DeclaredUniversity, registration.DeclaredCareer, recoveryHash }, ct);

    public Task<StoredAccount?> Find(string login, CancellationToken ct) =>
        db.Find<StoredAccount>("select account_id, login_identifier, password_hash, enabled from replica.lookup_access_account(@login)",
            new { login }, ct);

    public Task<bool> OpenSession(Guid account, string verifiedHash, byte[] token, CancellationToken ct) =>
        db.Single<bool>("select replica.open_session(@account, @verifiedHash, @token)", new { account, verifiedHash, token }, ct);

    public Task<Actor?> UseSession(byte[] token, CancellationToken ct) =>
        db.Find<Actor>("select account_id, login_identifier as login, university_id, student_id from replica.use_session(@token)", new { token }, ct);

    public Task CloseSession(byte[] token, CancellationToken ct) =>
        db.Execute("select replica.close_session(@token)", new { token }, ct);

    public Task<bool> ReplacePassword(Guid actor, string currentHash, string newHash, byte[] keepSession, CancellationToken ct) =>
        db.Single<bool>("select replica.replace_password(@actor, @currentHash, @newHash, @keepSession)",
            new { actor, currentHash, newHash, keepSession }, ct);

    public Task<bool> Recover(string login, byte[] recovery, string newHash, byte[] nextRecovery, CancellationToken ct) =>
        db.Single<bool>("select replica.recover_account(@login, @recovery, @newHash, @nextRecovery)",
            new { login, recovery, newHash, nextRecovery }, ct);

    public async Task<Profile> OwnProfile(Guid actor, CancellationToken ct) =>
        (await db.Document<Profile>("select replica.editable_profile(@actor)", new { actor }, ct))!;

    public async Task<Profile> VisibleProfile(Guid actor, Guid target, CancellationToken ct) =>
        (await db.Document<Profile>("select replica.visible_profile(@actor, @target)", new { actor, target }, ct))!;

    public async Task<Profile> UpdateProfile(Guid actor, ProfileEdit edit, CancellationToken ct) =>
        (await db.Document<Profile>("select replica.update_profile(@actor, @Alias, @Description, @DeclaredUniversity, @DeclaredCareer, @Version)",
            new { actor, edit.Alias, edit.Description, edit.DeclaredUniversity, edit.DeclaredCareer, edit.Version }, ct))!;

    public Task SetAvatar(Guid actor, string? avatar, CancellationToken ct) =>
        db.Execute("select replica.set_avatar(@actor, @avatar)", new { actor, avatar }, ct);

    public async Task<Page<Activity>> Activity(Guid actor, Guid target, Cursor? before, int limit, CancellationToken ct) =>
        Page<Activity>.From(await db.List<Activity>("select * from replica.profile_activity(@actor, @target, @BeforeTime, @BeforeId, @rows)",
            new { actor, target, before?.BeforeTime, before?.BeforeId, rows = limit + 1 }, ct), limit, row => new(row.CreatedAt, row.Id));
}
