using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyTurn.Api.Ask;
using MyTurn.Core;

namespace MyTurn.Api.Data;

/// <summary>Creates the tables and a believable clinic. Safe to run again: it only adds what is missing.</summary>
public static class Setup
{
    private static readonly string[] People =
    [
        "Lakshmi", "Ravi", "Fatima", "Joseph", "Anita", "Imran", "Kavya", "Suresh", "Priya", "Mohan", "Deepa", "Arun",
        "Sunita", "Vikram", "Neha", "George", "Rekha", "Sanjay", "Ayesha", "Kiran", "Padma", "Rahul", "Meena", "Thomas",
    ];

    private static readonly (string Title, string Text)[] Notes =
    [
        ("Collecting test reports", "Blood test and scan reports are ready after 5 pm at counter 3 on the ground floor. Bring your bill."),
        ("Pharmacy", "The pharmacy is next to the main entrance. It is open from 8 am to 10 pm every day."),
        ("Parking", "Cars and two-wheelers can park in the basement. It is free for the first two hours."),
        ("Toilets", "Toilets are at the end of the corridor on every floor. The one on the ground floor has wheelchair access."),
        ("Drinking water and food", "Free drinking water is beside the lift. The canteen on the first floor serves tea and snacks until 8 pm."),
        ("Paying the bill", "Pay at counter 1 with cash, card or UPI. You pay after you have seen the doctor."),
        ("Insurance", "The insurance desk is counter 4. Bring your insurance card and a photo ID before you see the doctor."),
        ("Bringing someone with you", "One family member can come into the doctor's room with you. Children must come with an adult."),
        ("Wheelchairs", "Ask the guard at the main door for a wheelchair. It is free, and a helper can push it."),
        ("Clinic hours", "The clinic is open Monday to Saturday from 9 am to 8 pm. It is closed on Sunday."),
        ("Booking the next visit", "Reception can write down your next visit before you go home. You can also call the clinic."),
        ("What to bring", "Bring your old prescriptions, your latest reports and a list of the medicines you take."),
        ("Wi-Fi", "The free Wi-Fi is called Sunrise Guest. Reception has today's password."),
        ("Feeling worse while waiting", "If you feel worse, have strong pain or trouble breathing, tell the nearest staff member now. Do not wait for your turn."),
        ("Missed your turn", "Come to reception or tap I'm here on your phone. You go back in after the next two patients."),
    ];

    public static async Task RunAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<MyTurnDb>();
        await db.Database.MigrateAsync();

        if (!await db.Doctors.AnyAsync())
        {
            db.Doctors.AddRange(
                new Doctor { Name = "Dr. Meera Rao", Speciality = "General medicine", Room = "2", UsualMinutes = 10 },
                new Doctor { Name = "Dr. Arjun Das", Speciality = "Eye care", Room = "5", UsualMinutes = 8 });
            await db.SaveChangesAsync();
        }

        var doctors = await db.Doctors.OrderBy(d => d.Id).ToListAsync();
        if (!await db.Staff.AnyAsync())
        {
            var password = services.GetRequiredService<IConfiguration>()["Setup:Password"]!;
            var hasher = new PasswordHasher<StaffMember>();
            StaffMember[] staff =
            [
                new() { Email = "desk@myturn.demo", Name = "Asha (reception)", Role = Roles.Reception },
                new() { Email = "meera@myturn.demo", Name = "Dr. Meera Rao", Role = Roles.Doctor, DoctorId = doctors[0].Id },
                new() { Email = "arjun@myturn.demo", Name = "Dr. Arjun Das", Role = Roles.Doctor, DoctorId = doctors[1].Id },
            ];
            foreach (var s in staff) s.PasswordHash = hasher.HashPassword(s, password);
            db.Staff.AddRange(staff);
        }

        var search = services.GetRequiredService<ClinicSearch>();
        if (!await db.Notes.AnyAsync())
            db.Notes.AddRange(Notes.Select(n => new ClinicNote { Title = n.Title, Text = n.Text }));
        await db.SaveChangesAsync();
        // Also catches notes that were saved while the model was missing.
        foreach (var note in await db.Notes.Where(n => n.TextEmbedding == null).ToListAsync()) search.Index(note);
        await db.SaveChangesAsync();

        await AddDemoDaysAsync(db, services.GetRequiredService<Clinic>(), doctors);
    }

    private static async Task AddDemoDaysAsync(MyTurnDb db, Clinic clinic, List<Doctor> doctors)
    {
        var (today, now) = (clinic.Today, clinic.Now);
        foreach (var doctor in doctors)
        {
            var existing = (await db.Queues.Where(q => q.DoctorId == doctor.Id).Select(q => q.Date).ToListAsync()).ToHashSet();
            for (var back = 6; back >= 0; back--)
            {
                var date = today.AddDays(-back);
                if (existing.Contains(date) || (back > 0 && date.DayOfWeek == DayOfWeek.Sunday)) continue;
                var random = new Random(date.DayNumber * 10 + (int)doctor.Id);
                var queue = new QueueDay(doctor.Id, date, QueueStore.NewJoinCode());
                if (back == 0) HalfADay(queue, doctor, now, random);
                else WholeDay(queue, doctor, now.AddDays(-back).Date.AddHours(3.5), random); // 9 am in India
                db.Queues.Add(queue);
            }
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Today: some people have been seen, one is with the doctor, and nine are waiting.</summary>
    private static void HalfADay(QueueDay queue, Doctor doctor, DateTime now, Random random)
    {
        const int seen = 6, waiting = 9;
        var time = now.AddMinutes(-(seen + 0.5) * doctor.UsualMinutes);
        for (var i = 0; i < seen + 1 + waiting; i++) queue.Join(Pick(random), Guid.NewGuid(), "Phone", time.AddMinutes(-20 + i * 3));
        queue.CallNext(null, doctor.Name, time);
        for (var i = 1; i <= seen; i++) queue.CallNext(i, doctor.Name, time = time.AddMinutes(doctor.UsualMinutes * (0.7 + random.NextDouble() * 0.55)));
        queue.NextVersion();
    }

    private static void WholeDay(QueueDay queue, Doctor doctor, DateTime opened, Random random)
    {
        var arrivals = Enumerable.Range(0, random.Next(32, 46))
            .Select(_ => opened.AddMinutes(random.NextDouble() < 0.6 ? random.Next(0, 150) : random.Next(150, 420)))
            .Order().ToList();
        var (time, next) = (opened, 0);
        int? inRoom = null;
        while (next < arrivals.Count || queue.Waiting.Count > 0)
        {
            while (next < arrivals.Count && arrivals[next] <= time) queue.Join(Pick(random), Guid.NewGuid(), "Phone", arrivals[next++]);
            if (queue.Waiting.Count == 0) { time = arrivals[next]; continue; }
            queue.CallNext(inRoom, doctor.Name, time);
            inRoom = queue.Current!.Number;
            if (random.NextDouble() < 0.05)
            {
                queue.Missed(inRoom.Value, doctor.Name, time = time.AddMinutes(2));
                if (random.NextDouble() < 0.7) queue.Return(inRoom.Value, "Phone", time);
                inRoom = null;
                continue;
            }
            time = time.AddMinutes(doctor.UsualMinutes * (0.5 + random.NextDouble() * 1.1));
            // The next visit starts now, or the room is empty until someone comes.
            if (queue.Waiting.Count == 0 && next < arrivals.Count && arrivals[next] > time) { queue.Finish(inRoom.Value, doctor.Name, time); inRoom = null; }
        }
        queue.Close("Reception", time);
        queue.NextVersion();
    }

    private static string Pick(Random random) => People[random.Next(People.Length)];
}
