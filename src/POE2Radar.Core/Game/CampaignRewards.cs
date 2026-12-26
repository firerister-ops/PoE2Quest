namespace POE2Radar.Core.Game;

public sealed partial class CampaignGuide
{
    private bool LetterRewardPending => !RewardObserved("shambrin") && !Known("FinalLetterSkillBook") &&
        !_reached.Contains("tracker/FinalLetterSkillBook");
    private bool RecoverLetter => LetterRewardPending && Known("jamanra") && Known("G2_8") &&
        !_held.Contains("SuicideNote");
    private bool FindLetter => LetterRewardPending && (RecoverLetter || !RequirementKnown("SuicideNote"));
    private bool ReturnLetterFromDeshar => _area == "G2_8" && Known("jamanra") &&
        LetterRewardPending && _held.Contains("SuicideNote");
    private bool FinalBookPending => !RewardObserved("finalBook") && !Known("BeastKilledSkillBook");

    internal bool NeedsTrackedReturns => IsCampaign && _area switch
    {
        "G1_1" or "G1_4" or "G1_7" => true,
        "G2_1" => !CanBoard,
        "G2_8" => FindLetter,
        "G1_town" => !RequirementKnown("Lute") || !RequirementKnown("CraftingBenchTools"),
        "G1_13_2" => !RequirementKnown("CraftingBenchTools") || !Known(LeitisRescued),
        "G4_11_1b" => !RequirementKnown("GreatWhiteOneDrop") && !Known("KaomTotem"),
        _ => Stages.ContainsKey(_area)
    };

    // Match exact tracker steps in their campaign area.
    // These are directions, never inventory entries or proof of a hand-in.
    public void ObserveQuestStep(string quest, string objective)
    {
        if (!IsCampaign) return;
        quest = QuestTitles.GetValueOrDefault(quest.Trim(), quest.Trim());
        objective = objective.Trim();
        if (ObserveStage(quest, objective)) return;
        if (_area == "G1_4")
        {
            ObserveTreeStep(quest, objective);
            return;
        }
        if (_area == "G1_1" && quest == "Reaching Clearfell")
        {
            // Tracker can recover a missed death. A lagging kill instruction
            // cannot override a directly observed corpse in this instance.
            if (objective is "Enter the logging encampment" or "Войдите в лагерь" or "Open the Passive Skill Screen" or "Spend your Passive Skill Point")
                _legs.Add("local/millerExit");
            else if (objective is "Kill the Bloated Miller and end his rage" or "Убейте Раздувшегося мельника" or "Search for the Miller and find safety in Clearfell")
                _legs.Remove("local/millerExit");
            return;
        }
        if (_area == "G1_13_2" && quest == "The Trail of Corruption")
        {
            if (objective is "Talk to Leitis" or "Поговорите с Лейтис" or "Talk to Leitis in Clearfell" or "Поговорите с Лейтис в Клирфелле" or
                "You have freed the Executioner's prisoner. Talk to her." or
                "You have freed Leitis and she has returned to Clearfell. Return to Clearfell and speak to her.")
            {
                if (_passed.Add(LeitisRescued)) SaveProgress();
            }
            else if (objective is "Free the Prisoner" or "Освободите пленницу" or "The Executioner had an imprisoned woman nearby. Free her.")
            {
                _legs.Remove(Fighting);
                if (_legs.Add(Defeated)) SaveProgress();
            }
            return;
        }
        if (_area == "G2_8" && quest == "Tradition's Toll" && objective is
            "Look for the owner of the abandoned rhoa in Deshar" or "Search for a recent corpse" or
            "Search for evidence of Lailuma's fate" or "Отыщите свежий труп" or "Найдите свидетельства судьбы Лайлумы")
        {
            if (_legs.Add("searchLetter")) SaveProgress();
            return;
        }
        if (_area is "G2_8" or "G2_town" && quest == "Tradition's Toll")
        {
            if (objective is "Quest Complete" or "Задание выполнено")
            {
                if (!RewardObserved("shambrin"))
                {
                    RecordReward("shambrin");
                    SaveProgress();
                }
                return;
            }
            if (objective is "Use the Book of Specialisation" or "Используйте Книгу специализации")
            {
                if (_reached.Add("tracker/FinalLetterSkillBook")) SaveProgress();
                return;
            }
        }
        var item = (quest, objective) switch
        {
            ("Tradition's Toll", "Return the letter to someone in the Ardura Caravan" or
                "Return the Final Letter to Shambrin" or "Return the Final Letter" or "Верните прощальное письмо")
                when _area is "G2_8" or "G2_town" => "SuicideNote",
            ("The Lost Lute", "Return Una's Lute to her") => "Lute",
            ("Finding the Forge", "Bring the tools back to Renly") => "CraftingBenchTools",
            ("Tribal Medicine", "Find a use for the Shark Fin") => "GreatWhiteOneDrop",
            _ => null
        };
        if (item == null || Known(item) || !_reached.Add("tracker/" + item)) return;
        SaveProgress();
    }

    private bool RequirementKnown(string key) => Known(key) ||
        (key == "lachlann" && (Known("RingOfTheCount") || Known("G1_11"))) ||
        (key is "Lute" or "CraftingBenchTools" or "GreatWhiteOneDrop" or "SuicideNote" && _reached.Contains("tracker/" + key));

    private (string Key, string Item)? BookSource => _area switch
    {
        "G1_11" => ("crowbell", "CrowbellSkillBook"),
        "G1_town" => ("una", "Lute"),
        "G2_4_1" => ("kabala", "SerpentClanCasterBossDrop"),
        "G2_town" => ("shambrin", "FinalLetterSkillBook"),
        "G3_3" => ("silver", "QuadrillaSkillBook"),
        "G3_16" when Known("SacrificialHeart") => ("sacrifice", "AggoratDagger"),
        "G4_town" => ("tujen", "BlindBeastSkillBook"),
        "G5_4" => ("armando", "DwarvenPipeBossSkillBook"),
        "G_Endgame_Town" => ("finalBook", "BeastKilledSkillBook"),
        _ => null
    };

    internal bool TracksGrants => IsCampaign && (BookSource != null || _area is "G3_16" or "G5_town");

    private long? _itemLeftAt, _grantAt;
    private string? _dialogueReward;
    private DateTime _dialogueAt;

    // Transient evidence must never cross a login, character or area boundary.
    internal void ResetRewardEvidence()
    {
        _grantAt = _itemLeftAt = null;
        _dialogueReward = null;
    }

    public bool RewardObserved(string key) => _passed.Contains("reward/" + key);

    private void ObserveItemChange(string? removed)
    {
        if (removed == null || BookSource is not { } source || source.Item != removed) return;
        _itemLeftAt = Environment.TickCount64;
        CorrelateBook();
    }

    private void CorrelateBook()
    {
        // Inventory polling and log writes may arrive in either order. The
        // longest separation in the paired recordings is under three seconds.
        if (_itemLeftAt is not long left || _grantAt is not long grant ||
            Math.Abs(left - grant) > 3000 || BookSource is not { } source) return;
        _itemLeftAt = _grantAt = null;
        RecordReward(source.Key);
    }

    internal void ObserveDialogue(string message, DateTime at)
    {
        var key = (_area, message) switch
        {
            ("G5_town", "Cedrus: Oh, how I've missed you, Veronica...") when Known("G5_6") || Known("CyclopsBossDrop") => "veronica",
            ("G_Endgame_Town", "Doryani: Let us speak. There is no time to waste.") when Known("G6_6_2") => "finalBook",
            _ => null
        };
        if (key == null) return;
        _dialogueReward = key;
        _dialogueAt = at;
    }

    internal void ObservePointGrant(DateTime at)
    {
        if (!IsCampaign) return;
        if (_dialogueReward is { } key && (at - _dialogueAt).TotalSeconds is >= 0 and <= 30)
        {
            _dialogueReward = null;
            RecordReward(key);
            SaveProgress();
        }
        else if (BookSource != null)
        {
            _grantAt = Environment.TickCount64;
            CorrelateBook();
            SaveProgress();
        }
    }

    private void RecordReward(string key)
    {
        // The pair proves the grant. The adjacent item or named dialogue
        // identifies the likely source, independently of encounter flags.
        _passed.Add("reward/" + key);
        if (_current?.Rule.Key == key) _current = null;
        if (_nearby?.Rule.Key == key) _nearby = null;
    }
}
