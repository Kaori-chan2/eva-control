// EVA Control - EQ state: which profile is active, debounced saving and applying.
using System;
using System.Linq;
using System.Windows.Forms;

namespace EvaControl
{
    class EqManager
    {
        public readonly EqStore Store;
        readonly Settings cfg;
        readonly Timer applyTimer = new Timer { Interval = 250 };
        public event Action Changed;

        public EqManager(Settings cfg)
        {
            this.cfg = cfg;
            Store = EqStore.Load(cfg.Lang);
            Localize(cfg.Lang);
            applyTimer.Tick += (s, e) => { applyTimer.Stop(); ApplyNow(); };
            if (Active == null) cfg.EqProfile = Store.Profiles[0].Name;
        }

        public bool On { get { return cfg.EqOn; } }

        /// Set while a game with its own profile is running (wins over the user's choice until it closes).
        public EqProfile Override;
        public EqProfile Active { get { return Store.Find(cfg.EqProfile); } }

        /// Built-in presets follow the program language unless the user renamed them.
        public void Localize(string lang)
        {
            foreach (var p in Store.Profiles.Where(x => x.BuiltIn != null))
            {
                string tr = Presets.NameOf(p.BuiltIn, "tr"), en = Presets.NameOf(p.BuiltIn, "en");
                if (p.Name != tr && p.Name != en) continue;
                string target = Presets.NameOf(p.BuiltIn, lang);
                if (p.Name == target || Store.Find(target) != null) continue;
                if (cfg.EqProfile == p.Name) cfg.EqProfile = target;
                p.Name = target;
            }
            Store.Save(); cfg.Save();
        }

        public void SetOn(bool on) { cfg.EqOn = on; cfg.Save(); RequestApply(); }
        public void Select(string name) { if (Store.Find(name) == null) return; cfg.EqProfile = name; cfg.Save(); RequestApply(); }

        /// Called after any edit: saves and applies shortly after (so slider drags don't flood the disk).
        public void RequestApply() { applyTimer.Stop(); applyTimer.Start(); if (Changed != null) Changed(); }

        public void ApplyNow()
        {
            try
            {
                Store.Save();
                EngineCfg.Write(cfg);                                   // our own sound module
            }
            catch (Exception ex) { Program.Log("eq apply: " + ex.Message); }
        }

        /// Back to the first-run state: built-in presets only, with their original values.
        public void ResetAll()
        {
            Store.Profiles.Clear();
            Store.Profiles.AddRange(EqStore.Load(cfg.Lang, fresh: true).Profiles);
            cfg.EqProfile = Store.Profiles[0].Name;
            Store.Save(); cfg.Save(); RequestApply();
        }
    }
}
