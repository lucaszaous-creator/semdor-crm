using Clinica.Crm.Contracts;

namespace Clinica.Crm;

public sealed record ReceptionNotice(string Id, string Kind, int AppointmentId, string Name, string Phone,
    DateTimeOffset StartsAt, string Professional, string Specialty, DateTimeOffset At, string? ConversationId);

/// <summary>
/// Os avisos da recepção (out/2026): o que o paciente respondeu ao lembrete da agenda e quem
/// não respondeu, para a secretária ENXERGAR e correr atrás — antes isso só aparecia na tela de
/// relacionamento. A leitura vem da agenda que a ponte sincroniza (a resposta é classificada
/// lá, pela mesma regra do balcão do Clinica), e as três regras moram aqui, num lugar só:
///
/// - <b>confirmed</b>: confirmou nas últimas 48 h, para um horário que ainda vai acontecer;
/// - <b>not-coming</b>: avisou que não vem (ou pediu para remarcar) — fica até o horário
///   passar, porque é a vaga que a recepção precisa remarcar e oferecer;
/// - <b>no-answer</b>: o lembrete saiu há pelo menos 3 h, ninguém respondeu e o horário é
///   nas próximas 36 h — é a ligação que a recepção ainda consegue fazer a tempo.
/// </summary>
public static class ReceptionNotices
{
    public static readonly TimeSpan ConfirmedWindow = TimeSpan.FromHours(48), SilenceAfter = TimeSpan.FromHours(3), Horizon = TimeSpan.FromHours(36);

    public static ReceptionNotice[] From(ClinicSnapshot? snapshot, IReadOnlyCollection<Conversation> conversations, DateTimeOffset now)
    {
        if (snapshot is null) return [];
        string? Conversation(string phone) => conversations.Where(c => c.Contact == phone)
            .OrderBy(c => c.Closed).ThenByDescending(c => SmsChannel.Is(c)).ThenByDescending(c => c.UpdatedAt).FirstOrDefault()?.Id;
        var result = new List<ReceptionNotice>();
        foreach (var a in snapshot.Appointments.Where(a => a.Status == "scheduled" && a.StartsAt > now))
        {
            var kind = a.Answer switch
            {
                "confirmed" when a.AnsweredAt is { } answered && now - answered <= ConfirmedWindow => "confirmed",
                "not-coming" => "not-coming",
                "" when a.Confirmation == "notified" && a.NotifiedAt is { } sent && now - sent >= SilenceAfter && a.StartsAt - now <= Horizon => "no-answer",
                _ => null
            };
            if (kind is null) continue;
            var moment = kind == "no-answer" ? a.NotifiedAt!.Value + SilenceAfter : a.AnsweredAt ?? a.StartsAt;
            result.Add(new(kind + ":" + a.Id, kind, a.Id, a.Name, a.Phone, a.StartsAt, a.Professional, a.SpecialtyName, moment, Conversation(a.Phone)));
        }
        // Quem pede ação vem primeiro (não vem, depois sem resposta), e dentro de cada um o
        // horário mais próximo — é a ordem em que a recepção precisa ligar.
        return result.OrderBy(n => n.Kind switch { "not-coming" => 0, "no-answer" => 1, _ => 2 }).ThenBy(n => n.StartsAt).ToArray();
    }
}
