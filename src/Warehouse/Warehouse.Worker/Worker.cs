using Npgsql;

namespace Warehouse.Worker;

// ETL : lit la base opérationnelle (notes-db) et remplit l'entrepôt (warehouse-db) d'agrégats.
public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly string _source;
    private readonly string _warehouse;
    private readonly TimeSpan _interval;

    public Worker(ILogger<Worker> logger, IConfiguration config)
    {
        _logger = logger;
        _source = config.GetConnectionString("Source")!;
        _warehouse = config.GetConnectionString("Warehouse")!;
        _interval = TimeSpan.FromSeconds(config.GetValue("Etl:IntervalSeconds", 30));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await EnsureSchemaAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunEtlAsync(stoppingToken);
                _logger.LogInformation("Agrégats de l'entrepôt mis à jour.");
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Cycle ETL en échec (bases pas prêtes ?) : {msg}", ex.Message);
            }

            try { await Task.Delay(_interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    // Crée les tables d'agrégats ; retente tant que l'entrepôt n'est pas joignable.
    private async Task EnsureSchemaAsync(CancellationToken ct)
    {
        const string ddl = @"
CREATE TABLE IF NOT EXISTS notes_par_matiere (
    matiere text PRIMARY KEY,
    nombre  integer NOT NULL,
    maj     timestamptz NOT NULL
);
CREATE TABLE IF NOT EXISTS notes_par_auteur (
    auteur_id uuid PRIMARY KEY,
    nombre    integer NOT NULL,
    maj       timestamptz NOT NULL
);
CREATE TABLE IF NOT EXISTS stats_globales (
    id               integer PRIMARY KEY,
    total_notes      integer NOT NULL,
    notes_avec_fiche integer NOT NULL,
    nombre_matieres  integer NOT NULL,
    maj              timestamptz NOT NULL
);";

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var conn = new NpgsqlConnection(_warehouse);
                await conn.OpenAsync(ct);
                await using var cmd = new NpgsqlCommand(ddl, conn);
                await cmd.ExecuteNonQueryAsync(ct);
                _logger.LogInformation("Schéma de l'entrepôt prêt.");
                return;
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                _logger.LogWarning("Entrepôt pas encore joignable : {msg}. Nouvel essai dans 5 s.", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }

    private async Task RunEtlAsync(CancellationToken ct)
    {
        // --- Extraction depuis notes-db ---
        var parMatiere = new List<(string Matiere, int Nombre)>();
        var parAuteur = new List<(Guid Auteur, int Nombre)>();
        int total = 0, avecFiche = 0;

        await using (var src = new NpgsqlConnection(_source))
        {
            await src.OpenAsync(ct);

            await using (var cmd = new NpgsqlCommand(
                @"SELECT ""Subject"", COUNT(*) FROM notes GROUP BY ""Subject"" ORDER BY ""Subject""", src))
            await using (var r = await cmd.ExecuteReaderAsync(ct))
                while (await r.ReadAsync(ct))
                    parMatiere.Add((r.GetString(0), (int)r.GetInt64(1)));

            await using (var cmd = new NpgsqlCommand(
                @"SELECT ""AuthorId"", COUNT(*) FROM notes GROUP BY ""AuthorId""", src))
            await using (var r = await cmd.ExecuteReaderAsync(ct))
                while (await r.ReadAsync(ct))
                    parAuteur.Add((r.GetGuid(0), (int)r.GetInt64(1)));

            await using (var cmd = new NpgsqlCommand(
                @"SELECT COUNT(*), COUNT(""FileId"") FROM notes", src))
            await using (var r = await cmd.ExecuteReaderAsync(ct))
                if (await r.ReadAsync(ct))
                {
                    total = (int)r.GetInt64(0);
                    avecFiche = (int)r.GetInt64(1);
                }
        }

        // --- Chargement dans warehouse-db (remplacement complet, transaction) ---
        await using var wh = new NpgsqlConnection(_warehouse);
        await wh.OpenAsync(ct);
        await using var tx = await wh.BeginTransactionAsync(ct);

        await ExecAsync(wh, tx, "TRUNCATE notes_par_matiere", ct);
        foreach (var (matiere, nombre) in parMatiere)
        {
            await using var cmd = new NpgsqlCommand(
                "INSERT INTO notes_par_matiere (matiere, nombre, maj) VALUES (@m, @n, now())", wh, tx);
            cmd.Parameters.AddWithValue("m", matiere);
            cmd.Parameters.AddWithValue("n", nombre);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await ExecAsync(wh, tx, "TRUNCATE notes_par_auteur", ct);
        foreach (var (auteur, nombre) in parAuteur)
        {
            await using var cmd = new NpgsqlCommand(
                "INSERT INTO notes_par_auteur (auteur_id, nombre, maj) VALUES (@a, @n, now())", wh, tx);
            cmd.Parameters.AddWithValue("a", auteur);
            cmd.Parameters.AddWithValue("n", nombre);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await using (var cmd = new NpgsqlCommand(@"
INSERT INTO stats_globales (id, total_notes, notes_avec_fiche, nombre_matieres, maj)
VALUES (1, @t, @f, @m, now())
ON CONFLICT (id) DO UPDATE SET
    total_notes      = EXCLUDED.total_notes,
    notes_avec_fiche = EXCLUDED.notes_avec_fiche,
    nombre_matieres  = EXCLUDED.nombre_matieres,
    maj              = EXCLUDED.maj", wh, tx))
        {
            cmd.Parameters.AddWithValue("t", total);
            cmd.Parameters.AddWithValue("f", avecFiche);
            cmd.Parameters.AddWithValue("m", parMatiere.Count);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    private static async Task ExecAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string sql, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn, tx);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
