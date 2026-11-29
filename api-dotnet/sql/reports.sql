-- MachineIQ: downtime queries for SQL Server / Azure SQL.
-- Run these in Azure Data Studio, SSMS or the Azure portal's query editor against the MachineIQ database.
-- Table and column names match src/MachineIQ.Api/Data/MachineIqDbContext.cs.

-- FloorDay is already the floor's local day. Azure SQL's clock runs in UTC, so set the dates by hand
-- if you're running this late in the evening.
DECLARE @To   date = CAST(GETDATE() AS date);
DECLARE @From date = DATEADD(day, -6, @To);
DECLARE @RepeatAt int = 3;

-- 1. Downtime by machine, worst first
SELECT  j.MachineId,
        m.Type,
        COUNT(*)                          AS Jams,
        SUM(j.DurationSeconds) / 60.0     AS DowntimeMinutes,
        AVG(j.DurationSeconds * 1.0)      AS AvgSecondsPerJam
FROM    JamEvents j
JOIN    Machines  m ON m.Id = j.MachineId
WHERE   j.FloorDay BETWEEN @From AND @To
GROUP BY j.MachineId, m.Type
ORDER BY DowntimeMinutes DESC;

-- 2. Repeat jams: same jam on the same machine @RepeatAt+ times in one day
SELECT  FloorDay, MachineId, Problem, COUNT(*) AS TimesThatDay
FROM    JamEvents
WHERE   FloorDay BETWEEN @From AND @To
  AND   Problem <> 'Something broke'
GROUP BY FloorDay, MachineId, Problem
HAVING  COUNT(*) >= @RepeatAt
ORDER BY FloorDay DESC, TimesThatDay DESC;

-- 3. What fixes each problem most often (the top fix per problem)
WITH FixCounts AS (
    SELECT  Problem, FixUsed, COUNT(*) AS Times,
            ROW_NUMBER() OVER (PARTITION BY Problem ORDER BY COUNT(*) DESC, FixUsed) AS Rnk
    FROM    JamEvents
    WHERE   FixUsed IS NOT NULL
      AND   FloorDay BETWEEN @From AND @To
    GROUP BY Problem, FixUsed
)
SELECT Problem, FixUsed AS TopFix, Times
FROM   FixCounts
WHERE  Rnk = 1
ORDER BY Times DESC;

-- 4. First shift vs second shift
SELECT  Shift, COUNT(*) AS Jams, SUM(DurationSeconds) / 60.0 AS DowntimeMinutes
FROM    JamEvents
WHERE   FloorDay BETWEEN @From AND @To
GROUP BY Shift;

-- 5. Weekly trend per machine (last 6 months)
SELECT  MachineId,
        DATEADD(week, DATEDIFF(week, 0, FloorDay), 0) AS WeekStarting,
        COUNT(*) AS Jams
FROM    JamEvents
WHERE   FloorDay >= DATEADD(month, -6, CAST(GETDATE() AS date))
GROUP BY MachineId, DATEADD(week, DATEDIFF(week, 0, FloorDay), 0)
ORDER BY MachineId, WeekStarting;
