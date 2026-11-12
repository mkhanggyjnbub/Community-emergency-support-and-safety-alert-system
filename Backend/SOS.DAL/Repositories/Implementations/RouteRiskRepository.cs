using System.Data;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SOS.DAL.Database;
using SOS.DAL.Repositories.Interfaces;
using SOS.DAL.Repositories.Models;

namespace SOS.DAL.Repositories.Implementations;

public sealed class RouteRiskRepository : IRouteRiskRepository
{
    private readonly SosDbContext _dbContext;

    public RouteRiskRepository(SosDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<RouteRiskHazardData>> GetHazardsAlongRouteAsync(
        IReadOnlyList<RouteRiskCoordinateData> coordinates,
        double checkpointDistanceMeters,
        double dangerousRouteBufferMeters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(coordinates);
        if (coordinates.Count < 2)
            throw new ArgumentException("A route requires at least two coordinates.", nameof(coordinates));
        if (!double.IsFinite(checkpointDistanceMeters) || checkpointDistanceMeters <= 0)
            throw new ArgumentOutOfRangeException(nameof(checkpointDistanceMeters));
        if (!double.IsFinite(dangerousRouteBufferMeters) || dangerousRouteBufferMeters <= 0)
            throw new ArgumentOutOfRangeException(nameof(dangerousRouteBufferMeters));

        var connection = _dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) await connection.OpenAsync(cancellationToken);

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = Sql;
            AddParameter(command, "route_wkt", BuildLineStringWkt(coordinates));
            AddParameter(command, "checkpoint_distance_m", checkpointDistanceMeters);
            AddParameter(command, "dangerous_route_buffer_m", dangerousRouteBufferMeters);

            var results = new List<RouteRiskHazardData>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                results.Add(new RouteRiskHazardData(
                    reader.GetString(0),
                    reader.GetGuid(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetDouble(4),
                    reader.GetDouble(5)));
            }

            return results;
        }
        finally
        {
            if (shouldClose) await connection.CloseAsync();
        }
    }

    private static void AddParameter(IDbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static string BuildLineStringWkt(IReadOnlyList<RouteRiskCoordinateData> coordinates)
    {
        var builder = new StringBuilder("LINESTRING(");
        for (var index = 0; index < coordinates.Count; index++)
        {
            var coordinate = coordinates[index];
            if (!double.IsFinite(coordinate.Latitude) || coordinate.Latitude is < -90 or > 90
                || !double.IsFinite(coordinate.Longitude) || coordinate.Longitude is < -180 or > 180)
            {
                throw new ArgumentException("The route contains an invalid coordinate.", nameof(coordinates));
            }

            if (index > 0) builder.Append(',');
            builder.Append(coordinate.Longitude.ToString("R", CultureInfo.InvariantCulture));
            builder.Append(' ');
            builder.Append(coordinate.Latitude.ToString("R", CultureInfo.InvariantCulture));
        }

        return builder.Append(')').ToString();
    }

    private const string Sql = """
        WITH input AS (
            SELECT ST_SetSRID(ST_GeomFromText(@route_wkt), 4326) AS route_geometry
        ),
        active_checkpoints AS (
            SELECT
                'checkpoint'::text AS hazard_type,
                checkpoint_id AS target_id,
                checkpoint_name AS target_name,
                risk_level,
                ST_Distance(location::geography, input.route_geometry::geography) AS distance_m,
                0::double precision AS overlap_m
            FROM checkpoint
            CROSS JOIN input
            WHERE status = 'approved'
              AND visibility = 'public'
              AND expires_at > clock_timestamp()
              AND ST_DWithin(
                    location::geography,
                    input.route_geometry::geography,
                    @checkpoint_distance_m)
        ),
        active_routes AS (
            SELECT
                'dangerous_route'::text AS hazard_type,
                route_id AS target_id,
                route_name AS target_name,
                risk_level,
                ST_Distance(path_geometry::geography, input.route_geometry::geography) AS distance_m,
                ST_Length(
                    ST_Intersection(
                        input.route_geometry,
                        ST_Buffer(
                            path_geometry::geography,
                            @dangerous_route_buffer_m)::geometry
                    )::geography
                ) AS overlap_m
            FROM dangerous_route
            CROSS JOIN input
            WHERE status = 'approved'
              AND visibility = 'public'
              AND expires_at > clock_timestamp()
              AND ST_DWithin(
                    path_geometry::geography,
                    input.route_geometry::geography,
                    @dangerous_route_buffer_m)
        ),
        active_zones AS (
            SELECT
                'danger_zone'::text AS hazard_type,
                zone_id AS target_id,
                zone_name AS target_name,
                risk_level,
                0::double precision AS distance_m,
                ST_Length(
                    ST_Intersection(
                        input.route_geometry,
                        boundary_geometry
                    )::geography
                ) AS overlap_m
            FROM danger_zone
            CROSS JOIN input
            WHERE status = 'approved'
              AND expires_at > clock_timestamp()
              AND ST_Intersects(boundary_geometry, input.route_geometry)
        )
        SELECT hazard_type, target_id, target_name, risk_level, distance_m, overlap_m
        FROM active_checkpoints
        UNION ALL
        SELECT hazard_type, target_id, target_name, risk_level, distance_m, overlap_m
        FROM active_routes
        UNION ALL
        SELECT hazard_type, target_id, target_name, risk_level, distance_m, overlap_m
        FROM active_zones;
        """;
}
