package com.machineiq.assistant;

import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.function.Function;
import java.util.stream.Collectors;

/**
 * Turns the Jam helper's log (sent from the operator's phone) into a short, plain-text summary
 * the assistant can reason over: which jams hit this machine, how long they took, and which
 * fixes actually worked. Only machine, problem, fix and time are used: the log holds no names.
 */
public final class FloorHistory {

    /** One fixed jam from the phone's log. {@code at} is epoch milliseconds. */
    public record Entry(String machine, String problem, String fix, int secs, long at) {
    }

    static final int DAYS = 30;
    private static final int TOP_PROBLEMS = 5;
    private static final int TOP_FIXES = 3;

    private FloorHistory() {
    }

    /**
     * Summary of the last {@value #DAYS} days. With a machine id, the machine comes first and the
     * rest of the floor is a short comparison; without one, the whole floor is summarized.
     * Returns an empty string when there is nothing to say.
     */
    public static String summarize(List<Entry> log, String machineId, Instant now, ZoneId zone) {
        if (log == null || log.isEmpty()) {
            return "";
        }
        long from = now.minus(Duration.ofDays(DAYS)).toEpochMilli();
        List<Entry> recent = log.stream()
                .filter(e -> e.at() >= from && e.at() <= now.toEpochMilli() && e.problem() != null)
                .toList();
        if (recent.isEmpty()) {
            return "";
        }

        StringBuilder sb = new StringBuilder();
        boolean oneMachine = machineId != null && !machineId.isBlank();
        if (oneMachine) {
            List<Entry> mine = recent.stream().filter(e -> machineId.equalsIgnoreCase(e.machine())).toList();
            sb.append(machineId).append(", last ").append(DAYS).append(" days: ");
            if (mine.isEmpty()) {
                sb.append("no jams logged.\n");
            } else {
                sb.append(mine.size()).append(" jams, ").append(minutes(mine)).append(" min down.\n");
                describeProblems(sb, mine);
                LocalDate today = LocalDate.ofInstant(now, zone);
                Map<String, Long> todayCounts = mine.stream()
                        .filter(e -> LocalDate.ofInstant(Instant.ofEpochMilli(e.at()), zone).equals(today))
                        .collect(Collectors.groupingBy(Entry::problem, LinkedHashMap::new, Collectors.counting()));
                if (!todayCounts.isEmpty()) {
                    sb.append("Today on ").append(machineId).append(": ")
                            .append(todayCounts.entrySet().stream().map(t -> t.getKey() + " x" + t.getValue())
                                    .collect(Collectors.joining(", ")))
                            .append('\n');
                }
            }
            sb.append('\n');
        }

        sb.append("Whole floor, last ").append(DAYS).append(" days: ")
                .append(recent.size()).append(" jams, ").append(minutes(recent)).append(" min down.\n");
        sb.append("Machines with the most jams: ")
                .append(top(recent, Entry::machine, TOP_PROBLEMS).entrySet().stream()
                        .map(t -> t.getKey() + " (" + t.getValue() + ")").collect(Collectors.joining(", ")))
                .append('\n');
        if (!oneMachine) {
            describeProblems(sb, recent);
        }
        return sb.toString().trim();
    }

    private static void describeProblems(StringBuilder sb, List<Entry> entries) {
        Map<String, List<Entry>> byProblem = entries.stream()
                .collect(Collectors.groupingBy(Entry::problem));
        byProblem.entrySet().stream()
                .sorted(Comparator.comparingInt((Map.Entry<String, List<Entry>> e) -> e.getValue().size()).reversed()
                        .thenComparing(Map.Entry.comparingByKey()))
                .limit(TOP_PROBLEMS)
                .forEach(p -> {
                    List<Entry> list = p.getValue();
                    sb.append("- ").append(p.getKey()).append(": ").append(list.size()).append(list.size() == 1 ? " time, about " : " times, about ")
                            .append(Math.round(list.stream().mapToInt(Entry::secs).average().orElse(0) / 60.0))
                            .append(" min each");
                    Map<String, Long> fixes = top(list.stream().filter(e -> e.fix() != null && !e.fix().isBlank()).toList(),
                            Entry::fix, TOP_FIXES);
                    if (!fixes.isEmpty()) {
                        sb.append(". What fixed it: ").append(fixes.entrySet().stream()
                                .map(f -> "\"" + f.getKey() + "\" (" + f.getValue() + ")")
                                .collect(Collectors.joining(", ")));
                    }
                    sb.append('\n');
                });
    }

    private static Map<String, Long> top(List<Entry> entries, Function<Entry, String> key, int limit) {
        return entries.stream()
                .filter(e -> key.apply(e) != null)
                .collect(Collectors.groupingBy(key, Collectors.counting()))
                .entrySet().stream()
                .sorted(Map.Entry.<String, Long>comparingByValue().reversed().thenComparing(Map.Entry.comparingByKey()))
                .limit(limit)
                .collect(Collectors.toMap(Map.Entry::getKey, Map.Entry::getValue, (a, b) -> a, LinkedHashMap::new));
    }

    private static long minutes(List<Entry> entries) {
        return Math.round(entries.stream().mapToLong(Entry::secs).sum() / 60.0);
    }
}
