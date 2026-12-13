using System;
using System.IO;
using System.Linq;
using BEPFTU.Base;
using UnityEngine;

namespace BEPFTU.DevAnimationEditer
{
    internal sealed partial class AnimationEditor
    {
        private const string Filter = "C# (*.cs)\0*.cs\0\0";
        private static string Projects => ModPaths.SaveFolder("DevAnimationEditer");
        private static string lastImageFolder;
        private static readonly AttackKind[] Kinds = { AttackKind.Single, AttackKind.Ranged, AttackKind.Mass, AttackKind.MassEach };

        private static string KindName(AttackKind kind) =>
            kind == AttackKind.Single ? T("単体攻撃", "Single target") :
            kind == AttackKind.Ranged ? T("遠距離攻撃", "Ranged") :
            kind == AttackKind.Mass ? T("広域・合算", "Mass · Summation") : T("広域・個別", "Mass · Individual");

        private void SelectKind() => Pick(T("攻撃範囲", "Attack range"), Kinds, KindName, kind =>
        {
            if (draft.Kind == kind) return;
            draft.Kind = kind;
            ResetDistance();
            Edited();
            status.text = !draft.IsArea ? KindName(kind) :
                T("広域攻撃は命中前4.9秒、命中後14.9秒までです。", "Mass attacks allow 4.9 s before and 14.9 s after impact.");
        });

        private void SelectExample()
        {
            var flurry = T("蒼の連斬", "Azure Flurry");
            var arc = T("金の弧", "Golden Arc");
            var star = T("星の雨", "Starfall");
            var titles = new[] { arc, flurry, T("蒼の光条", "Azure Ray"), star, star, T("消え方の比較", "Fade comparison") };
            var kinds = new[] { AttackKind.Single, AttackKind.Single, AttackKind.Ranged, AttackKind.Mass, AttackKind.MassEach, AttackKind.Single };
            Pick(T("作例を開く", "Open example"), Enumerable.Range(0, titles.Length).ToArray(),
                i => KindName(kinds[i]) + "    " + titles[i],
                i => Replace(() =>
                {
                    var sample = i == 1 ? Examples.AzureFlurry() : i == 5 ? Examples.FadeComparison() : Examples.Create(kinds[i]);
                    Load(sample, null, false, titles[i]);
                    status.text = T("作例を編集できます。スペースキーで再生・一時停止。", "Edit this example or press Space to play or pause.");
                }));
        }

        private void Replace(Action replace)
        {
            if (dirty) Confirm(T("未保存の変更を破棄して続けますか？", "Discard unsaved changes?"), replace);
            else replace();
        }

        private void Load(AttackAnimation animation, string path, bool imported, string name = null)
        {
            animation.Validate();
            draft.ReleaseImages();
            draft = animation;
            ResetDistance();
            filename = path;
            draftTitle = name;
            dirty = imported;
            tab = InspectorTab.Motion;
            endKey = false;
            Select(0);
            Stop();
            status.text = path ?? T("手順を選択して編集します。", "Select a step to edit.");
        }

        private void SelectVanilla()
        {
            if (vanilla == null) vanilla = VanillaAnimations.List();
            Pick(T("バニラの攻撃ダイスを複製   [Motion] は基本動作とエフェクトのみ",
                   "Copy a vanilla attack die    [Motion] = basic pose and effect only"),
                vanilla, item => item.Label, item => Replace(() =>
                {
                    var animation = AttackAnimation.Create(item.Import());
                    animation.Kind = item.Kind;
                    Load(animation, null, true, item.PageName + "    #" + item.Die);
                    status.text = (item.IsPartial ? T("基本動作のみ   ", "Basic motion only   ") : T("攻撃側を複製   ", "Copied attacker   ")) + item.Label;
                }), T("ページ名・ID・ActionScript で検索", "Search page name, ID or ActionScript"));
        }

        private void OpenFile()
        {
            preview.Silence();
            playing = false;
            RefreshClock();
            string path = NativeFileDialog.Choose(T("出力したC#を開く", "Open exported C#"), Filter, "cs",
                filename == null ? Projects : Path.GetDirectoryName(filename), owner: surface.Window.Handle);
            if (path == null) return;
            var animation = AnimationStore.Read(path);
            try
            {
                foreach (var item in animation.Images)
                    if (!item.Decode()) throw new InvalidDataException(item.Name);
            }
            catch { animation.ReleaseImages(); throw; }
            Load(animation, path, false);
        }

        private void Save(bool saveAs)
        {
            preview.Silence();
            playing = false;
            RefreshClock();
            string path = filename;
            if (path == null || saveAs)
                path = NativeFileDialog.Choose(T("保存   ファイル名は半角英数字と _ で指定", "Save    Use letters A-Z, digits and _ for the ID"),
                    Filter, "cs", filename == null ? Projects : Path.GetDirectoryName(filename),
                    filename == null ? "MyAttack.cs" : Path.GetFileName(filename), surface.Window.Handle);
            if (path == null) return;
            int external = AnimationStore.Write(path, draft, true);
            filename = path;
            dirty = false;
            Draw();
            string action = "ActionScript=\"" + AnimationStore.Identifier(path) + "\"";
            if (saveAs) GUIUtility.systemCopyBuffer = action;
            status.text = (saveAs ? T("出力・コピー済み   ", "Exported and copied   ") + action : T("保存しました   ", "Saved   ") + path)
                + (external == 0 ? "" : T("    画像を埋め込みリソースに設定してください   ", "    Set images to Embedded Resource   ") + external);
        }

        private void ImportImage()
        {
            preview.Silence();
            playing = false;
            RefreshClock();
            string path = NativeFileDialog.Choose(T("画像を読み込む", "Import an image"),
                "PNG / JPEG\0*.png;*.jpg;*.jpeg\0\0", "png", lastImageFolder, owner: surface.Window.Handle);
            if (path == null) return;
            lastImageFolder = Path.GetDirectoryName(path);
            if (new FileInfo(path).Length > AnimationImage.MaxBytes)
                throw new InvalidDataException(T("画像は8 MiBまでです。", "Image limit: 8 MiB."));
            var bytes = File.ReadAllBytes(path);
            var match = draft.Images.Find(i => i.Bytes.SequenceEqual(bytes));
            if (match != null) { AssignImage(match.Name); return; }
            string name = Path.GetFileName(path);
            for (int n = 2; draft.Images.Exists(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)); ++n)
                name = Path.GetFileNameWithoutExtension(path) + "_" + n + Path.GetExtension(path);
            var item = new AnimationImage { Name = name, Bytes = bytes };
            var check = AttackAnimation.Create(draft.Steps.Select(s => s.Copy()).ToList());
            check.Steps[selected].Image = name;
            check.Images.AddRange(draft.Images.Where(existing =>
                check.Steps.Any(step => string.Equals(step.Image, existing.Name, StringComparison.OrdinalIgnoreCase))));
            check.Images.Add(item);
            check.Validate();
            if (!item.Decode()) throw new InvalidDataException(name);
            draft.Images.Add(item);
            AssignImage(name);
            status.text = T("画像を追加しました   ", "Imported   ") + name;
        }
    }
}
