package com.machineiq.web;

import com.machineiq.assistant.AssistantService.Answer;
import com.machineiq.assistant.FloorAssistantService;
import com.machineiq.assistant.FloorHistory;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.List;

/** Endpoints the phone Jam helper calls. */
@RestController
@RequestMapping("/api/floor")
public class FloorController {

    private final FloorAssistantService assistant;

    public FloorController(FloorAssistantService assistant) {
        this.assistant = assistant;
    }

    /** One fixed jam from the phone's log. Only machine, problem, fix and timing: no names. */
    public record JamLogEntry(
            @NotBlank @Size(max = 20) String machine,
            @NotBlank @Size(max = 60) String problem,
            @Size(max = 200) String fix,
            @Min(0) @Max(24 * 3600) int secs,
            @Min(0) long at
    ) {
    }

    public record FloorAskRequest(
            @NotBlank @Size(max = 500) String question,
            @Pattern(regexp = "^[A-Z]{2,3}-\\d{2}$") String machineId,
            @Size(max = 60) String problem,
            @Size(max = 2000) List<@Valid JamLogEntry> history
    ) {
    }

    @PostMapping("/ask")
    public Answer ask(@Valid @RequestBody FloorAskRequest req) {
        List<FloorHistory.Entry> log = req.history() == null ? List.of() : req.history().stream()
                .map(e -> new FloorHistory.Entry(e.machine(), e.problem(), e.fix(), e.secs(), e.at()))
                .toList();
        return assistant.ask(req.question().trim(), req.machineId(), req.problem(), log);
    }
}
