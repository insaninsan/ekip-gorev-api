using TeamTasks.Api.Domain;

namespace TeamTasks.Api.Http;

/// <summary>İsteği yapan kullanıcı. Her istek için bir tane oluşturulur, middleware doldurur.</summary>
public class CurrentUser
{
    private User? _user;

    public User User
    {
        get => _user ?? throw new InvalidOperationException("Kullanıcı henüz belirlenmedi.");
        set => _user = value;
    }
}
