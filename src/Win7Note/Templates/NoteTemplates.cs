using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Win7Note
{
    public sealed class NoteTemplate
    {
        public string Key;
        public string Name;
        public string FileName;
        public bool AsksForCharacterName;
        internal Func<string, string> Builder;

        public string Build(string characterName)
        {
            return Builder == null ? "" : Builder(characterName ?? "");
        }
    }

    public static class NoteTemplates
    {
        static readonly List<NoteTemplate> templates = BuildAll();

        public static List<NoteTemplate> All()
        {
            return new List<NoteTemplate>(templates);
        }

        public static NoteTemplate Find(string key)
        {
            foreach (NoteTemplate template in templates)
                if (template.Key == key) return template;
            return null;
        }

        static List<NoteTemplate> BuildAll()
        {
            return new List<NoteTemplate>
            {
                new NoteTemplate { Key = "three-act", Name = "3-Act Beat Sheet", FileName = "Three-Act Beat Sheet", Builder = delegate(string name) { return ThreeAct(); } },
                new NoteTemplate { Key = "save-the-cat", Name = "Save the Cat Beat Sheet", FileName = "Save the Cat Beat Sheet", Builder = delegate(string name) { return SaveTheCat(); } },
                new NoteTemplate { Key = "seven-point", Name = "7-Point Beat Sheet", FileName = "7-Point Beat Sheet", Builder = delegate(string name) { return SevenPoint(); } },
                new NoteTemplate { Key = "heros-journey", Name = "Hero's Journey Beat Sheet", FileName = "Hero's Journey Beat Sheet", Builder = delegate(string name) { return HerosJourney(); } },
                new NoteTemplate { Key = "romance", Name = "Romance Beat Sheet", FileName = "Romance Beat Sheet", Builder = delegate(string name) { return Romance(); } },
                new NoteTemplate { Key = "mystery", Name = "Mystery Beat Sheet", FileName = "Mystery Beat Sheet", Builder = delegate(string name) { return Mystery(); } },
                new NoteTemplate { Key = "story-bible", Name = "Story Bible", FileName = "Story Bible", Builder = delegate(string name) { return StoryBible(); } },
                new NoteTemplate { Key = "character-sheet", Name = "Character Sheet...", FileName = "Character", AsksForCharacterName = true, Builder = delegate(string name) { return CharacterSheet(name); } }
            };
        }

        // Interlinks every project template back to the Story Bible so beat sheets,
        // character sheets etc. are part of the wiki graph from the moment they are created.
        public static string WithProjectLink(string content, string key)
        {
            if (string.IsNullOrEmpty(content) || key == "story-bible") return content;
            if (content.IndexOf("[[Story Bible]]", StringComparison.OrdinalIgnoreCase) >= 0) return content;
            string line = key == "character-sheet" ? "*Part of [[Story Bible]]*" + "\n" : "Project: [[Story Bible]]" + "\n";
            int newline = content.IndexOf('\n');
            if (newline < 0) return content + "\n\n" + line;
            return content.Substring(0, newline + 1) + "\n" + line + content.Substring(newline + 1);
        }

        // Numbered webnovel chapter page created by the Writer's Zone "Next chapter" button.
        public static string ChapterPage(int number, int targetWords)
        {
            string targetLine = targetWords > 0 ? "Target: ~" + targetWords.ToString("N0") + " words\n\n" : "";
            return "# Chapter " + number + "\n\n"
                + "Project: [[Story Bible]]\n\n"
                + targetLine
                + "## Hook — end the chapter on this\n\n\n"
                + "## Scene beats\n- Goal:\n- Obstacle:\n- Twist:\n\n"
                + "## Draft\n\n\n"
                + "## Author's note (optional)\n\n\n"
                + "## Before posting\n"
                + "- [ ] Proofread (F7 spellcheck, then read aloud)\n"
                + "- [ ] Ends on a hook or question\n"
                + "- [ ] Chapter title set\n"
                + "- [ ] Posted on Patreon early access\n"
                + "- [ ] Posted on Webnovel (tick after publishing, then save)\n"
                + "- [ ] Posted / scheduled at release time\n"
                + "- [ ] Advance chapters still ahead:\n";
        }

        static string Beat(string heading, string percent, string prompts)
        {
            return "### " + heading + " (" + percent + ")\n- " + prompts + "\n\n";
        }

        static string ThreeAct()
        {
            return "# Three-Act Beat Sheet\n\n" +
                "Target words: 0 / 80,000 · Genre: · POV:\n\n" +
                "## Act I — Setup (0–25%)\n" +
                Beat("Opening image", "0–1%", "The world before change. One image that captures the flaw.") +
                Beat("Ordinary world", "1–10%", "What normal looks like and why it cannot hold.") +
                Beat("Inciting incident", "10–12%", "The event that disrupts normal.") +
                Beat("Debate / refusal", "12–20%", "Why the protagonist hesitates — and what forces a choice.") +
                Beat("Plot point 1 — crossing the threshold", "20–25%", "Commitment to the new world; no way back.") +
                "## Act II — Confrontation (25–75%)\n" +
                Beat("Fun and games / rising action", "25–50%", "New rules, allies, enemies, small wins and costs.") +
                Beat("Midpoint reversal", "50%", "A truth or event that changes the goal from reaction to action.") +
                Beat("Bad guys close in", "50–65%", "Pressure tightens; the plan starts to fail.") +
                Beat("All is lost", "65–70%", "The lowest point and the apparent death of the goal.") +
                Beat("Dark night of the soul", "70–73%", "The lesson the protagonist finally sees.") +
                Beat("Plot point 2 — climax begins", "73–75%", "A new plan built on that lesson.") +
                "## Act III — Resolution (75–100%)\n" +
                Beat("Climax", "75–90%", "The final confrontation; the protagonist proves the change.") +
                Beat("Falling action", "90–98%", "Consequences settle.") +
                Beat("Final image", "98–100%", "Mirrors the opening image, transformed.") +
                "## Cast and links\n- Protagonist: [[Protagonist]]\n- Antagonist: [[Antagonist]]\n- World: [[Story Bible]]\n";
        }

        static string SaveTheCat()
        {
            return "# Save the Cat Beat Sheet\n\n" +
                "Target words: 0 / 85,000 · Genre:\n\n" +
                "## Act I\n" +
                Beat("Opening image", "0–1%", "Before snapshot — tone, mood, flaw.") +
                Beat("Theme stated", "4–5%", "Someone says what the story is really about.") +
                Beat("Set-up", "1–10%", "Introduce the hero's world, wants and broken parts.") +
                Beat("Catalyst", "10%", "The life-changing event.") +
                Beat("Debate", "10–20%", "Should they go? What is at stake?") +
                Beat("Break into two", "20%", "The hero chooses Act II and leaves the old world.") +
                "## Act II — Fun and games\n" +
                Beat("B story", "22%", "A relationship or subplot carrying the theme.") +
                Beat("Fun and games", "20–50%", "The promise of the premise.") +
                Beat("Midpoint", "50%", "False victory or false defeat; stakes rise.") +
                Beat("Bad guys close in", "50–75%", "The opposition gains ground.") +
                Beat("All is lost", "75%", "Whiff of death; the lowest point.") +
                Beat("Dark night of the soul", "75–80%", "Grief, reflection, and the theme surfaces.") +
                "## Act III\n" +
                Beat("Break into three", "80%", "A and B stories combine into the answer.") +
                Beat("Finale", "80–99%", "Five-part finale: gathering, planning, executing, high tower, new world.") +
                Beat("Final image", "99–100%", "Opposite of the opening image.") +
                "## Cast and links\n- Hero: [[Protagonist]]\n- Theme carrier: [[Mentor]]\n- World: [[Story Bible]]\n";
        }

        static string SevenPoint()
        {
            return "# 7-Point Beat Sheet\n\n" +
                "Target words: 0 / 80,000 · Genre:\n\n" +
                "## The seven points\n" +
                Beat("1. Hook", "0–5%", "The starting state and the flaw that makes it unsustainable.") +
                Beat("2. Plot turn 1", "20%", "An outside event or decision launches the conflict.") +
                Beat("3. Pinch point 1", "35%", "Pressure from the antagonist forces the protagonist to act.") +
                Beat("4. Midpoint", "50%", "The protagonist moves from reaction to action; the goal shifts.") +
                Beat("5. Pinch point 2", "65%", "The antagonist strikes back; the stakes become personal.") +
                Beat("6. Plot turn 2", "80%", "The final piece clicks into place for the climax.") +
                Beat("7. Resolution", "90–100%", "The answer to the dramatic question and the new normal.") +
                "## Story notes\n- What does the protagonist want vs. need?\n- What does the antagonist want, and why is it reasonable to them?\n- Links: [[Protagonist]] · [[Antagonist]] · [[Story Bible]]\n";
        }

        static string HerosJourney()
        {
            return "# Hero's Journey Beat Sheet\n\n" +
                "Target words: 0 / 90,000 · Genre:\n\n" +
                "## Departure\n" +
                Beat("1. Ordinary world", "0–8%", "The hero's familiar world and the seed of unease.") +
                Beat("2. Call to adventure", "8–12%", "The invitation or disruption.") +
                Beat("3. Refusal of the call", "12–18%", "Fear, duty or doubt holds the hero back.") +
                Beat("4. Meeting the mentor", "18–22%", "Guidance, a gift, or a push forward.") +
                Beat("5. Crossing the first threshold", "22–25%", "The hero commits and enters the special world.") +
                "## Initiation\n" +
                Beat("6. Tests, allies and enemies", "25–45%", "Learning the new rules and who can be trusted.") +
                Beat("7. Approach to the inmost cave", "45–55%", "Preparation for the central challenge.") +
                Beat("8. The ordeal", "55–65%", "The greatest trial; symbolic death and rebirth.") +
                Beat("9. Reward", "65–72%", "The prize, and the cost of taking it.") +
                "## Return\n" +
                Beat("10. The road back", "72–82%", "The consequences chase the hero home.") +
                Beat("11. Resurrection", "82–92%", "The final test proves the transformation.") +
                Beat("12. Return with the elixir", "92–100%", "The gift brought home changes the ordinary world.") +
                "## Cast and links\n- Hero: [[Protagonist]]\n- Mentor: [[Mentor]]\n- Shadow: [[Antagonist]]\n";
        }

        static string Romance()
        {
            return "# Romance Beat Sheet\n\n" +
                "Target words: 0 / 75,000 · Heat level: · POV:\n\n" +
                "## Act I — Setup\n" +
                Beat("Opening: two separate worlds", "0–8%", "Show what each lead lacks before they meet.") +
                Beat("The meet", "8–15%", "The first charged encounter and the first impression.") +
                Beat("No way", "15–22%", "Why a relationship is impossible or unwise.") +
                Beat("Adhesion", "22–30%", "A force keeps them in each other's orbit.") +
                "## Act II — Falling\n" +
                Beat("Fun and games / growing intimacy", "30–45%", "Banter, vulnerability, small risks.") +
                Beat("Midpoint of intimacy", "45–55%", "A kiss, confession or turning point raises the stakes.") +
                Beat("Rising conflict / secrets surface", "55–68%", "Old wounds and outside pressure collide with the bond.") +
                Beat("Break-up / dark moment", "68–78%", "The relationship appears lost; the internal wound wins.") +
                "## Act III — HEA / HFN\n" +
                Beat("Grand gesture", "78–88%", "One or both leads choose love over fear.") +
                Beat("Reunion and proof", "88–95%", "The change is tested and shown in action.") +
                Beat("Happily ever after / for now", "95–100%", "A new shared world, mirroring the opening.") +
                "## Links\n- Lead A: [[Protagonist]]\n- Lead B: [[Love Interest]]\n- World: [[Story Bible]]\n";
        }

        static string Mystery()
        {
            return "# Mystery Beat Sheet\n\n" +
                "Target words: 0 / 80,000 · Subgenre: · Sleuth:\n\n" +
                "## Act I — The puzzle appears\n" +
                Beat("The crime", "0–5%", "The body, the theft, the disappearance — on the page.") +
                Beat("Sleuth and stakes", "5–12%", "Who investigates, and why they cannot walk away.") +
                Beat("First round of suspects and clues", "12–22%", "Introduce the closed circle and the first fair-play clues.") +
                Beat("First turning point", "22–25%", "A second crime, a lie exposed, or a threat to the sleuth.") +
                "## Act II — Investigation\n" +
                Beat("Interviews and alibis", "25–40%", "Each suspect reveals a secret — not all of them the killer's.") +
                Beat("Red herrings", "40–50%", "A credible wrong answer that the evidence seems to support.") +
                Beat("Midpoint twist", "50%", "The sleuth's theory collapses or the case widens.") +
                Beat("Escalation", "50–68%", "The culprit counterattacks; the sleuth's flaw causes a mistake.") +
                Beat("Dark moment", "68–75%", "All is lost and the sleuth sees what they missed.") +
                "## Act III — Reveal\n" +
                Beat("Gathering the suspects", "75–85%", "The trap is set with evidence in place.") +
                Beat("The reveal", "85–95%", "Method, motive, opportunity — every clue accounted for.") +
                Beat("Aftermath", "95–100%", "The cost of the truth and what it changes.") +
                "## Clue ledger\n- [[Clue 1]] — introduced in Chapter: · paid off in Chapter:\n- [[Suspect 1]] — secret: · alibi:\n- [[Sleuth]] — flaw that nearly costs the case:\n";
        }

        static string StoryBible()
        {
            return "# Story Bible\n\n" +
                "## Premise\n- Logline:\n- Themes and motifs:\n- Tone and comparable titles:\n\n" +
                "## Characters\n- [[Protagonist]] — want, need, wound, arc\n- [[Antagonist]] — goal and reason they believe they are right\n- [[Mentor]]\n- [[Love Interest]]\n\n" +
                "## World and rules\n- Setting:\n- Magic, technology or society rules (and costs):\n- What ordinary people believe that is wrong:\n\n" +
                "## Timeline\n- Day 1:\n- Inciting incident:\n- Midpoint:\n- Climax:\n\n" +
                "## Locations\n- [[Location 1]] — sensory details, purpose in the plot\n- [[Location 2]]\n\n" +
                "## Continuity ledger\n- Names, spellings and titles:\n- Dates, distances and travel times:\n- Objects that must be tracked:\n\n" +
                "## Open questions\n- [ ] \n";
        }

        static string CharacterSheet(string name)
        {
            string character = string.IsNullOrWhiteSpace(name) ? "New Character" : name.Trim();
            return "# " + character + "\n\n" +
                "## Snapshot\n- Role:\n- Age / pronouns:\n- Occupation:\n- One-line description:\n\n" +
                "## Core\n- **Want** (external goal):\n- **Need** (internal truth):\n- **Wound** (what broke them):\n- **Flaw** (how they sabotage themselves):\n- **Arc** (from → to):\n\n" +
                "## Voice\n- Speech rhythm and vocabulary:\n- Habits, tells and gestures:\n- What they never say out loud:\n\n" +
                "## Relationships\n- [[Protagonist]] —\n- [[Antagonist]] —\n- Family / allies:\n\n" +
                "## Backstory\n- Key events before page one:\n- Secrets and reveals:\n\n" +
                "## Scene notes\n- [ ] First appearance:\n- [ ] Turning-point scene:\n- [ ] Final image:\n";
        }
    }
}
