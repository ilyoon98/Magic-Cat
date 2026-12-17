#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using V = UnityEngine.Vector2Int;
using Random = UnityEngine.Random;

// Copy to Assets in an isolated QA project. Never put this in the shipping player.
public sealed class BalancePlay : MonoBehaviour
{
    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
    static string Arg(string key, string fallback)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, key);
        return i >= 0 ? args[i + 1] : fallback;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || Application.companyName != "CatsPlayQA" ||
            Application.productName != "BalancePlay17" || !Root.EndsWith("BalancePlay17"))
            throw new InvalidOperationException("Use a separate copy with the QA identity");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("BalanceActive", true);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!SessionState.GetBool("BalanceActive", false) || Application.productName!="BalancePlay17") return;
        SessionState.SetBool("BalanceActive", false);
        new GameObject("Play checks").AddComponent<BalancePlay>();
    }

    readonly V[] directions = { V.right, V.up, V.left, V.down };
    static int Dist(V a,V b) => Math.Abs(a.x-b.x)+Math.Abs(a.y-b.y);
    static Tile TileAt(V pos) => BoardManager.Instance.GetTile(pos);
    static FloorObject Floor(V pos) => FloorObjectManager.Instance.GetAt(pos);
    static bool Trap(V pos) => Floor(pos) is { Type: FloorObject.ObjectType.Trap, IsActive: true };
    static bool Free(Tile tile) => tile && !tile.IsOccupied && !tile.IsWall;
    static PlayerUnit Hero => TurnManager.Instance.GetPlayer();
    static List<EnemyUnit> Enemies => EnemyManager.Instance.GetActiveEnemies();
    static GameManager Game => GameManager.Instance;
    static StageManager Stage => StageManager.Instance;
    int stage, map, seed, errors;
    string policy, prefix;
    System.Random attention;
    float deadline;
    void Update()
    {
        if (Time.realtimeSinceStartup > deadline || errors > 0)
        {
            Debug.Log("[Balance] aborted " + prefix);
            EditorApplication.Exit(2);
        }
    }

    // Sample the actual generator without instantiating thousands of boards.
    void Layouts(int n,bool verify)
    {
        var type = typeof(StageManager);
        var create = type.GetMethod("CreateMapLayout", BindingFlags.Instance|BindingFlags.NonPublic);
        var layout = create.ReturnType;
        var player = layout.GetField("PlayerPosition");
        var mobs = layout.GetField("Enemies");
        var obstacles = layout.GetField("Walls");
        var floors = layout.GetField("FloorObjects");
        using var file = new StreamWriter(Path.Combine(Root,prefix+"-layout.csv"));
        file.WriteLine("stage,map,seed,player,exits,safeExits,direct,walkShot,safeWalkShot,warpShot,bossAxes,bossCell,layoutKey");
        for (int s=1;s<=3;s++)
        for (int m=1;m<=3;m++)
        {
            type.GetProperty("CurrentStage").SetValue(Stage,s);
            type.GetProperty("CurrentMap").SetValue(Stage,m);
            for (int i=0;i<n;i++)
            {
                Random.InitState(i);
                V? saved = m==1 ? null : new V(i%8,(i/8)%8);
                object data = create.Invoke(Stage,new object[]{saved});
                var p = (V)player.GetValue(data);
                var enemies = (List<(int id,V pos)>)mobs.GetValue(data);
                var walls = (List<V>)obstacles.GetValue(data);
                var items = (List<(FloorObject.ObjectType type,V pos)>)floors.GetValue(data);
                if(enemies.Count!=EnemySpawnManager.Instance.GetEnemyIndices(s,m).Count ||
                    items.Count!=((s,m) switch { (1,3) or (2,3)=>5,(2,2)=>4,_=>3 }))
                    throw new Exception($"Unexpected counts {s}/{m}/{i}");
                var cells = new HashSet<V>(walls);
                if (!cells.Add(p) || enemies.Any(e=>!cells.Add(e.pos)||Dist(e.pos,p)<4) ||
                    items.Any(f=>cells.Contains(f.pos)) || items.Select(f=>f.pos).Distinct().Count()!=items.Count) throw new Exception($"Invalid layout {s}/{m}/{i}");
                if(verify && s==1 && m==3 && !enemies.Select(e=>e.id).SequenceEqual(new[]{3,2,1}))
                    throw new Exception($"Unexpected Centaur guard types {i}");
                if(verify && s==2 && m==3)
                {
                    if(!enemies.Select(e=>e.id).SequenceEqual(new[]{6,4,4,4,4,7,7}))
                        throw new Exception($"Unexpected Golem guard types {i}");
                    int distance=Dist(enemies.Single(e=>e.id==6).pos,p);
                    if(distance<4 || distance>7) throw new Exception($"Golem distance {i}: {distance}");
                }
                bool Shot(V from)
                {
                    foreach(var d in directions)
                        for (var at=from+d;TileAt(at) && !walls.Contains(at);at+=d)
                            if (enemies.Any(e=>e.pos==at)) return true;
                    return false;
                }
                bool Safe(V v) => !items.Any(f=>f.pos==v && f.type==FloorObject.ObjectType.Trap);
                var exits = directions.Select(d=>p+d).Where(v=>TileAt(v) && !cells.Contains(v)).ToArray();
                int axes=0,boss=-1;
                if(s==3 && m==3)
                {
                    V target=enemies.Single(e=>e.id==11).pos;
                    boss=target.x+8*target.y;
                    bool Open(V v)=>TileAt(v) && !walls.Contains(v);
                    if(Open(target+V.left)||Open(target+V.right)) axes++;
                    if(Open(target+V.up)||Open(target+V.down)) axes++;
                    if(verify)
                    {
                        var heart=items.Single(f=>f.type==FloorObject.ObjectType.Heart).pos;
                        var traps=items.Where(f=>f.type==FloorObject.ObjectType.Trap).ToList();
                        if(Dist(heart,p)>Skill_Teleport.DefaultRange || traps.Count!=2 ||
                           traps.Any(f=>Dist(f.pos,p)<=1 || f.pos.x==target.x || f.pos.y==target.y))
                            throw new Exception($"Archmage floor mismatch {i}");
                        var free=Enumerable.Range(0,64).Select(k=>new V(k%8,k/8))
                            .Where(v=>!cells.Contains(v)).ToList();
                        var shots=free.Where(Shot).ToList();
                        int Gap(V v)=>shots.Min(at=>Dist(v,at));
                        int best=free.Where(v=>Safe(v) && Dist(v,p)<=Skill_Teleport.DefaultRange).Min(Gap);
                        if(Gap(heart)!=best) throw new Exception($"Missed opening shot {i}");
                    }
                }
                if(verify && (exits.Count(Safe)<2 || (boss>=0 && axes!=2)))
                    throw new Exception($"Unsafe layout {s}/{m}/{i}");
                string key=string.Join("|",enemies.Select(e=>$"{e.id}:{e.pos.x+8*e.pos.y}"))+";"+
                    string.Join("|",items.Select(f=>$"{f.type}:{f.pos.x+8*f.pos.y}"));
                int warp=0;
                if(s==3)
                    for(int x=0;x<8;x++) for(int y=0;y<8;y++)
                    {
                        V v=new V(x,y);
                        if(Dist(v,p)<=3 && !cells.Contains(v) && Safe(v) && Shot(v)) warp++;
                    }
                file.WriteLine($"{s},{m},{i},{p.x+8*p.y},{exits.Length},{exits.Count(Safe)},{(Shot(p)?1:0)},{exits.Count(Shot)},{exits.Count(v=>Safe(v)&&Shot(v))},{warp},{axes},{boss},{key}");
            }
        }
        Debug.Log("[Balance] layouts complete");
    }

    // Only current visible positions, warning markers, floors, health and action availability.
    (string action,V aim) Choose()
    {
        var h=Hero;
        V p=h.GridPos;
        var targets=Enemies.Where(e=>e && e.IsAlive).ToList();
        if (policy=="idle" || targets.Count==0 || h.HasActedThisTurn) return ("end",p);
        var line=directions.Select(d=>h.GetDirectionalAttackTarget(d))
            .Where(e=>e!=null).OrderBy(e=>e.IsBoss?0:e.currentHp).ToList();
        bool combat=policy!="evade";
        if(policy=="fixed")
        {
            var right=h.GetDirectionalAttackTarget(V.right);
            return h.CanAttack && right ? ("attack",right.GridPos) : ("end",p);
        }
        bool limited=policy=="limited";
        bool overlook=limited && attention.NextDouble()<.2;
        bool danger=TileAt(p).IsDanger;
        bool skills=policy=="precise" || limited;
        bool Ready(int key) => h.GetSkill(key).CanUse() && h.CanUseActionForSkill(h.GetSkill(key));
        bool canWarp=skills && stage==3 && Ready(1);
        bool canShoot=h.CanAttack || (skills && ((stage==3 && Ready(2)) || (stage==2 && Ready(1))));
        if(combat && line.Count>0 && (!danger || h.ActionsUsed==0 || !h.CanMove))
        {
            var aim=line[0].GridPos;
            if(skills && stage==3 && Ready(2)) return ("E",aim);
            if(skills && stage==2 && Ready(1)) return ("Q",aim);
            if(h.CanAttack) return ("attack",aim);
        }
        if(h.CanMove)
        {
            int Value(V v)
            {
                int near=targets.Min(e=>Dist(v,e.GridPos));
                int score=combat ? -near : near;
                if(TileAt(v).IsDanger && (v==p || !overlook)) score-=100;
                if(Trap(v) && !overlook) score-=55;
                if(Floor(v)?.Type==FloorObject.ObjectType.Heart && h.currentHp<h.maxHp) score+=30;
                if(!combat) return score;
                foreach(var d in directions)
                {
                    var hits=GridUtil.GetEnemiesInOpenLine(v,d);
                    if(hits.Count>0) score+= (canShoot?18:3) + (hits.Any(e=>e.IsBoss)?24:0);
                }
                if(v!=p && Dist(v,p)>1) score-=3;
                return score;
            }
            int best=Value(p);
            V dest=p;
            for(int x=0;x<8;x++) for(int y=0;y<8;y++)
            {
                V v=new V(x,y);
                if(Dist(v,p)>(canWarp?3:1) || !Free(TileAt(v))) continue;
                int score=Value(v);
                if(score>best) {best=score;dest=v;}
            }
            if(dest!=p) return Dist(dest,p)==1 ? ("move",dest) : ("Q",dest);
        }
        if(combat && line.Count>0 && h.CanAttack) return ("attack",line[0].GridPos);
        if(skills && stage==1 && Ready(1))
        {
            foreach(var e in targets.OrderBy(e=>Dist(p,e.GridPos)))
                foreach(var d in directions)
                {
                    V v=e.GridPos+d;
                    if(Dist(v,p)<Dist(e.GridPos,p) && Free(TileAt(v)) && !Floor(v))
                        return ("Q",v);
                }
        }
        if(skills && stage==2 && Ready(2))
        {
            var aim=directions.Select(d=>p+d).Where(v=>Free(TileAt(v)) && !Floor(v) && !TileAt(v).IsDanger).DefaultIfEmpty(p).First();
            if(aim!=p) return ("E",aim);
        }
        return ("end",p);
    }

    bool Focused => policy=="careful" || policy=="casual";
    // A cooling trap can rearm under a stationary hero. Treat it as a poor place to end a turn.
    bool TrapFloor(V v) => Floor(v)?.Type==FloorObject.ObjectType.Trap;
    bool watchFire;
    bool AvoidFire(V v) => watchFire && Floor(v) is
        { Type: FloorObject.ObjectType.Element, Element: FloorObject.ElementType.Fire };
    bool SafeStep(V v) => Free(TileAt(v)) && !Trap(v) && !TileAt(v).IsDanger && !AvoidFire(v);

    // Boss tests use the warning and available actions shown on the current board.
    // Prefer finishing a telegraphing enemy or hitting several targets in one line.
    (string action,V aim) ChooseBoss()
    {
        var h=Hero;
        V p=h.GridPos;
        var enemies=Enemies.Where(e=>e && e.IsAlive).ToList();
        if(h.HasActedThisTurn || enemies.Count==0) return ("end",p);
        bool danger=TileAt(p).IsDanger || TrapFloor(p);
        bool missed=policy=="casual" && attention.NextDouble()<.2;
        bool Ready(int k) => h.CanUseActionForSkill(h.GetSkill(k)) && h.GetSkill(k).CanUse();
        bool black=stage==2 && Ready(1);
        var lines=directions.Select(d=>GridUtil.GetEnemiesInOpenLine(p,d))
            .Where(row=>row.Count>0).OrderByDescending(row=>
                (row[0].currentHp==1?30:0) + (row[0].HasAttackIntent?10:0)
                + (black?row.Count*8:0) - row[0].currentHp).ToList();

        bool canEvade=h.CanMove && directions.Any(d=>SafeStep(p+d));
        bool reserveMove=danger && canEvade && h.ActionsUsed>0;
        if(!reserveMove && lines.Count>0)
        {
            var target=lines[0][0];
            if(black && (lines[0].Count>1 || !h.CanAttack || target.currentHp>1)) return ("Q",target.GridPos);
            if(h.CanAttack) return ("attack",target.GridPos);
            if(black) return ("Q",target.GridPos);
        }

        if(h.CanMove)
        {
            int Score(V v)
            {
                bool ignore=v!=p && missed;
                if(!ignore && TileAt(v).IsDanger) return -1000;
                if(!ignore && AvoidFire(v)) return -600;
                if(!ignore && TrapFloor(v)) return Trap(v)?-450:-180;
                int value=0;
                if(h.currentHp<h.maxHp && Floor(v)?.Type==FloorObject.ObjectType.Heart) value+=100;
                int nearest=enemies.Min(e=>Dist(e.GridPos,v));
                value+=Math.Min(nearest,4)*3;
                foreach(var enemy in enemies)
                {
                    var gap=enemy.GridPos-v;
                    if(enemy is GolemUnit && Math.Max(Math.Abs(gap.x),Math.Abs(gap.y))<=2) value-=16;
                    if(Dist(enemy.GridPos,v)==1) value-=6;
                }
                int best=0;
                foreach(var dir in directions)
                {
                    var hits=GridUtil.GetEnemiesInOpenLine(v,dir);
                    if(hits.Count==0) continue;
                    int shot=(h.CanAttack||black?32:5)+(hits[0].currentHp==1?6:0);
                    if(black) shot+=6*(hits.Count-1);
                    best=Math.Max(best,shot);
                }
                return value+best;
            }
            V dest=p;
            int best=Score(p);
            foreach(var d in directions)
            {
                V v=p+d;
                if(!Free(TileAt(v))) continue;
                int score=Score(v);
                if(score>best){best=score;dest=v;}
            }
            if(dest!=p) return ("move",dest);
        }
        if(stage==1 && h is ElementalPlayerUnit lumi && h.CanUseSkill)
        {
            foreach(var enemy in enemies.OrderBy(f=>Dist(p,f.GridPos)))
            foreach(var d in directions)
            {
                V v=enemy.GridPos+d;
                if(!Free(TileAt(v)) || Floor(v) || Dist(p,v)>=Dist(p,enemy.GridPos)) continue;
                if(Ready(1)) return ("Q",v);
                var cooldowns=((Skill_ElementPlace)h.GetSkill(1)).CaptureMapEntryCooldowns();
                if(cooldowns.Fire==0) return ("fire",v);
                if(cooldowns.Water==0) return ("water",v);
            }
        }
        if(stage==2 && Ready(2))
        {
            var choices=directions.Select(d=>p+d).Where(v=>SafeStep(v)&&!Floor(v))
                .OrderBy(v=>enemies.Min(f=>Dist(v,f.GridPos)));
            foreach(V v in choices) return ("E",v);
        }
        return ("end",p);
    }

    // Optional paired boss entry test. The only setup damage is on map 2.
    readonly Dictionary<(int stage,int seed),string> entries = new();
    int entryHp;
    bool healthStudy;

    void PrepareHealth(int hp)
    {
        if (Stage.CurrentMap!=2 || hp<1 || hp>3 || Hero.currentHp!=3 || Hero.maxHp!=3)
            throw new InvalidOperationException("Expected a fresh second map and HP 1..3");
        // Keep the next layout independent of random draws made by hit effects.
        var saved=Random.state;
        if(hp<3) Hero.TakeDamage(3-hp);
        Random.state=saved;
        if(Hero.currentHp!=hp) throw new InvalidOperationException("Setup damage failed");
    }

    void CheckEntry(StreamWriter boards)
    {
        if(Stage.CurrentStage!=stage || Stage.CurrentMap!=3 || Hero.currentHp!=entryHp ||
           Hero.maxHp!=3 || Hero.ActionsUsed!=0 || !Enemies.Any(f=>f.IsBoss))
            throw new Exception($"Entry mismatch {stage}/{seed}/{entryHp}");
        string board=Snapshot(false);
        if(entries.TryGetValue((stage,seed),out var prior) && prior!=board)
            throw new Exception($"Board changed {stage}/{seed}/{entryHp}");
        if(prior==null)
        {
            entries.Add((stage,seed),board);
            boards.WriteLine($"{stage},{seed},{board.Replace(',',':')}");
            boards.Flush();
        }
    }

    IEnumerator Fight(StreamWriter results, StreamWriter trace, StreamWriter boards)
    {
        attention=new System.Random(seed);
        PlayerPrefs.SetInt("MapClear_S1_M1",0);
        Random.InitState(seed);
        Game.StartGame(stage);
        for(int i=1;i<map;i++)
        {
            if(healthStudy && i==2) PrepareHealth(entryHp);
            Stage.AdvanceMap();
        }
        if(map==3 && Arg("-skipWarning","0")=="1") GameUI.Instance.HideBossWarning();
        yield return null;
        if(healthStudy) CheckEntry(boards);
        int priorHp=Hero.currentHp,healed=0,lost=0,firstHeal=0,firstHit=0;
        float start=Time.unscaledTime;
        int moves=0,attacks=0,q=0,e=0,inputs=0;
        string id=$"{policy},{stage},{map},{seed}";
        int spawns=Enemies.Count;
        if(!Hero || spawns==0 || Game.CurrentState!=GameManager.GameState.PlayerTurn)
            throw new Exception("Map did not start "+id);
        var seen=new HashSet<int>();
        var occupied=new HashSet<V>();
        int next=Time.frameCount+12;
        int turn=1;
        int firstBossHit=0;
        int warned=0,boxed=0,bossWarnings=0,overlap=0,peak=spawns,lastTurn=0;
        int cap=int.Parse(Arg("-turns","18"));
        int firstFrame=Time.frameCount;
        int bossCell=Enemies.Where(f=>f.IsBoss).Select(f=>f.GridPos.x+8*f.GridPos.y).DefaultIfEmpty(-1).First();
        int startCell=Hero.GridPos.x+8*Hero.GridPos.y;
        string state;
        while(true)
        {
            var h=Hero;
            var foes=Enemies;
            if(h && priorHp!=h.currentHp)
            {
                int delta=h.currentHp-priorHp;
                if(delta>0)
                {
                    healed+=delta;
                    if(firstHeal==0) firstHeal=turn;
                }
                else
                {
                    lost-=delta;
                    if(firstHit==0) firstHit=turn;
                }
                priorHp=h.currentHp;
            }
            peak=Math.Max(peak,foes.Count);
            foreach(var foe in foes) if(foe) seen.Add(foe.GetInstanceID());
            if(firstBossHit==0 && foes.Any(f=>f && f.IsBoss && f.currentHp<f.maxHp)) firstBossHit=turn;
            if(!h || !h.IsAlive || Game.CurrentState==GameManager.GameState.GameOver){state="dead";break;}
            if(foes.Count==0 || GameManager.IsResolvingVictory || Game.CurrentState==GameManager.GameState.MapClear){state="clear";break;}
            if(Time.unscaledTime-start>220) throw new Exception($"Stuck {id} {Game.CurrentState}");
            if(Game.CurrentState!=GameManager.GameState.PlayerTurn || GameUI.BlocksBattleInput ||
                h.IsInBoardMotion || SkillProjectile.HasActiveProjectiles || Time.frameCount<next)
            {
                yield return null;
                continue;
            }
            if(Stage.CurrentMapTurns>cap){state="limit";break;}
            turn=Stage.CurrentMapTurns;
            V pos=h.GridPos;
            int exits=directions.Count(d=>SafeStep(pos+d));
            if(lastTurn!=turn)
            {
                if(checkGolem && foes.Any(f=>f is GolemUnit && f.HasAttackIntent)){
                    if(TileAt(pos).IsDanger && exits==0)throw new Exception("trapped "+id+" turn "+turn);
                    Debug.Log("[Window] "+id+" "+turn+" "+(TileAt(pos).IsDanger?"danger":"safe")+" "+exits);
                }
                lastTurn=turn;
                if(TileAt(pos).IsDanger)
                {
                    warned++;
                    if(exits==0) boxed++;
                }
                if(foes.Any(f=>f.IsBoss && f.HasAttackIntent))
                {
                    bossWarnings++;
                    if(foes.Any(f=>!f.IsBoss && f.HasAttackIntent)) overlap++;
                }
            }
            var (action,aim)=Focused?ChooseBoss():Choose();
            occupied.Add(pos);
            string board=string.Join("|",foes.Select(f=>$"{f.name}:{f.GridPos.x+8*f.GridPos.y}:{f.currentHp}:{(f.HasAttackIntent?1:0)}"));
            trace.WriteLine($"{id},{turn},{Time.frameCount},{pos.x+8*pos.y},{h.currentHp},{(TileAt(pos).IsDanger?1:0)},{action},{aim.x+8*aim.y},{board},{exits}"+(healthStudy?$",{entryHp}":""));
            bool ok=true;
            switch(action)
            {
                case "water":
                case "fire":
                    ok=((ElementalPlayerUnit)h).TrySelectElement(action=="fire" ?
                        ElementalPlayerUnit.Element.Fire : ElementalPlayerUnit.Element.Water);
                    e++;
                    break;
                case "attack": ok=h.TryAttackToward(aim); attacks++;break;
                case "move": ok=h.TryMove(aim-pos);moves++;break;
                case "Q": ok=h.TryUseSkill(1,aim);q++;break;
                case "E": ok=h.TryUseSkill(2,aim);e++;break;
                default: TurnManager.Instance.SkipTurn();break;
            }
            if(!ok) throw new Exception($"Invalid action {id} {action} {aim}");
            if(action!="end" && action!="water" && action!="fire") TurnManager.Instance.OnPlayerActed();
            if(++inputs>cap*5) throw new Exception("Input loop "+id);
            next=Time.frameCount+(policy=="limited" || policy=="casual"?17:9);
            yield return null;
            yield return null;
        }
        int left=Enemies.Count;
        string killer=state=="dead"?GameManager.LastKillerName:"";
        string summary=$"{id},{state},{turn},{Hero?.currentHp??0},{killer},{spawns},{seen.Count},{left},{moves},{attacks},{q},{e},{inputs},{occupied.Count},{Time.frameCount-firstFrame},{firstBossHit},{bossCell},{startCell}";
        int bossHp=Enemies.Where(f=>f && f.IsBoss).Sum(f=>f.currentHp);
        summary+=$",{warned},{boxed},{bossWarnings},{overlap},{peak},{bossHp}";
        if(healthStudy)
        {
            if(entryHp+healed-lost!=(Hero?.currentHp??0)) throw new Exception($"HP mismatch {id}");
            summary+=$",{entryHp},{healed},{lost},{firstHeal},{firstHit}";
        }
        results.WriteLine(summary);
        results.Flush();trace.Flush();
        Debug.Log("[Balance] "+summary);
        Game.ReturnToIdle();
        yield return null;
        yield return null;
    }

    static string Snapshot(bool includeHealth=true)
    {
        var cells=new List<string>();
        for(int x=0;x<8;x++) for(int y=0;y<8;y++)
        {
            var pos=new V(x,y);
            var t=TileAt(pos);
            if(t.IsWall) cells.Add($"wall {pos}");
            if(t.OccupiedUnit is EnemyUnit foe) cells.Add($"{foe.EnemyIndex} {pos} {foe.currentHp}");
            if(Floor(pos)) cells.Add($"{Floor(pos).Type} {pos}");
        }
        return $"{Hero.GridPos} "+(includeHealth?Hero.currentHp+" ":"")+string.Join("|",cells);
    }

    IEnumerator Retries()
    {
        for(int s=1;s<=3;s++)
        {
            Random.InitState(11);
            Game.StartGame(s);
            for(int m=1;m<=3;m++)
            {
                if(m>1) Stage.AdvanceMap();
                GameUI.Instance.HideBossWarning();
                yield return null;
                string expected=Snapshot();
                Game.Pause();
                if(!Game.TryRetryCurrentMap()) throw new Exception($"Retry unavailable {s}/{m}");
                GameUI.Instance.HideBossWarning();
                yield return null;
                if(Stage.CurrentStage!=s || Stage.CurrentMap!=m || Snapshot()!=expected)
                    throw new Exception($"Retry mismatch {s}/{m}");
                Debug.Log($"[Balance] retry OK {s}/{m}");
            }
            Game.ReturnToIdle();
            yield return null;
            yield return null;
        }
    }

    // Separate fixture checks, never part of a scored combat.
    IEnumerator CheckRetryHp()
    {
        for(int s=1;s<=3;s++)
        for(int hp=1;hp<=2;hp++)
        {
            Random.InitState(11);
            Game.StartGame(s);
            Stage.AdvanceMap();
            PrepareHealth(hp);
            Stage.AdvanceMap();
            GameUI.Instance.HideBossWarning();
            yield return null;
            if(Hero.currentHp!=hp) throw new Exception($"Health changed {s}/{hp}");
            string initial=Snapshot();
            for(int pass=0;pass<2;pass++)
            {
                if(pass==0) { Hero.Heal(3); Game.Pause(); }
                else Hero.TakeDamage(hp);
                if(Game.CurrentState!=(pass==0?GameManager.GameState.Paused:GameManager.GameState.GameOver)
                   || !Game.TryRetryCurrentMap()) throw new Exception($"Cannot retry {s}/{hp}/{pass}");
                GameUI.Instance.HideBossWarning();
                yield return null;
                if(Snapshot()!=initial || Stage.CurrentMap!=3 || Stage.CurrentStage!=s ||
                   Hero.currentHp!=hp || Hero.maxHp!=3 || Game.CurrentState!=GameManager.GameState.PlayerTurn)
                    throw new Exception($"Retry mismatch {s}/{hp}/{pass}");
                Debug.Log($"[Balance] entry retry OK {s}/3 hp={hp} pass={pass}");
            }
            Game.ReturnToIdle();
            yield return null;
            yield return null;
        }
    }

    bool checkGolem;

    IEnumerator CheckGaps(){
        const BindingFlags privateInstance=BindingFlags.NonPublic|BindingFlags.Instance;
        var turn=typeof(GolemUnit).GetField("giantTurn",privateInstance);
        var aim=typeof(EnemyUnit).GetField("willAttackNextTurn",privateInstance);
        var refresh=typeof(TurnManager).GetMethod("RefreshAllEnemyWarnings",privateInstance);
        var gap=typeof(GolemUnit).GetField("slamGap",privateInstance);
        foreach(var test in new[]{"wall","blocked","overlap","normal","trap","decline"}){
            Random.InitState(11);
            Game.StartGame(2);Stage.AdvanceMap();Stage.AdvanceMap();GameUI.Instance.HideBossWarning();
            yield return null;
            EnemyManager.Instance.Reset();WallManager.Instance.ClearAll();FloorObjectManager.Instance.ClearAll();
            var p=new V(3,4);var end=new V(3,3);Hero.ForceMove(p);
            var boss=(GolemUnit)EnemySpawnManager.Instance.SpawnEnemy(6,new V(1,3));
            turn.SetValue(boss,2);
            if(test!="normal"){
                WallManager.Instance.PlaceWall(new V(3,5));
                WallManager.Instance.PlaceWall(new V(2,4));
                if(test=="trap")FloorObjectManager.Instance.Spawn(FloorObject.ObjectType.Trap,new V(4,4));
                else WallManager.Instance.PlaceWall(new V(4,4));
            }
            if(test=="wall"||test=="decline")WallManager.Instance.PlaceWall(new V(2,3));
            if(test=="blocked")WallManager.Instance.PlaceWall(end);
            if(test=="overlap"){
                var eye=EnemySpawnManager.Instance.SpawnEnemy(7,new V(5,3));
                aim.SetValue(eye,true);
            }
            for(int i=0;i<20;i++)yield return null;
            refresh.Invoke(TurnManager.Instance,new object[]{true});
            var safe=test=="normal"?new V(4,4):test=="blocked"?p:end;
            if(TileAt(safe).IsDanger|| (test=="normal"&&gap.GetValue(boss)!=null))throw new Exception("bad forecast "+test);
            if(test!="blocked"&&!TileAt(p).IsDanger)throw new Exception("origin not threatened "+test);
            if(test!="blocked"&&test!="decline"){
                if(!Hero.TryMove(safe-p))throw new Exception("move rejected "+test);
                TurnManager.Instance.OnPlayerActed();
            }
            for(int i=0;i<24;i++)yield return null;
            if(TileAt(safe).IsDanger)throw new Exception("moved gap "+test);
            if(!TileAt(new V(1,2)).IsDanger)throw new Exception("lost slam "+test);
            int hp=Hero.currentHp;
            TurnManager.Instance.SkipTurn();
            yield return null;
            for(int i=0;i<250 && Game.CurrentState==GameManager.GameState.EnemyTurn;i++) yield return null;
            if(Game.CurrentState==GameManager.GameState.EnemyTurn)throw new Exception("enemy timeout "+test);
            if(test=="decline"?Hero.currentHp>=hp:Hero.currentHp!=hp)throw new Exception($"wrong damage {test} {hp}->{Hero.currentHp}");
            if(test=="wall"&&!TileAt(new V(2,3)).IsWall)throw new Exception("wall moved");
            Debug.Log($"[GapTest] PASS {test} {hp}->{Hero.currentHp}");
            Game.ReturnToIdle();yield return null;yield return null;
        }
    }

    IEnumerator Start()
    {
        deadline=Time.realtimeSinceStartup+1800;
        Application.SetStackTraceLogType(LogType.Log,StackTraceLogType.None);
        Application.logMessageReceived+=(msg,stack,kind)=>{
            if(stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if(kind==LogType.Exception || kind==LogType.Error || kind==LogType.Assert) errors++;
        };
        prefix=Arg("-qaLabel","test");
        Time.captureDeltaTime=1f/30;
        yield return null;
        yield return null;
        TitleScreen.Instance.Hide();
        PlayerPrefs.SetInt("MapClear_S1_M1",0);
        bool verify=Arg("-check","0")=="1";
        checkGolem=Arg("-checkGolem","0")=="1";
        healthStudy=Arg("-entryHp","")!="";
        watchFire=Arg("-watchFire","0")=="1";
        int layouts=int.Parse(Arg("-layouts","1024"));
        if(layouts>0) Layouts(layouts,verify);
        if(verify && healthStudy) yield return CheckRetryHp();
        if(verify) yield return Retries();
        using var results=new StreamWriter(Path.Combine(Root,prefix+".csv"));
        using var trace=new StreamWriter(Path.Combine(Root,prefix+"-trace.csv"));
        using var boards=healthStudy?new StreamWriter(Path.Combine(Root,prefix+"-boards.csv")):null;
        boards?.WriteLine("stage,seed,layout");
        results.WriteLine("policy,stage,map,seed,result,turn,hp,killer,initial,seen,left,move,attack,Q,E,inputs,cells,simFrames,firstBossHit,bossCell,startCell,warned,boxed,bossWarnings,overlap,peak,bossHp"+(healthStudy?",entryHp,healed,lost,firstHeal,firstHit":""));
        trace.WriteLine("policy,stage,map,seed,turn,frame,cell,hp,danger,input,aim,enemies,safeSteps"+(healthStudy?",entryHp":""));
        foreach(var value in Arg("-seeds","11").Split(','))
        foreach(var policyName in Arg("-policies","precise,limited,fixed,evade,idle").Split(','))
        foreach(var level in Arg("-maps","11,12,13,21,22,23,31,32,33").Split(','))
        {
            seed=int.Parse(value);
            policy=policyName;
            stage=level[0]-'0'; map=level[1]-'0';
            if(healthStudy && map!=3) throw new Exception("Entry HP requires a boss map");
            if(healthStudy && stage==3 && Focused) continue; // Aster uses the teleport policy.
            if(healthStudy && stage!=3 && policy=="precise" && Arg("-policies","").Split(',').Contains("careful"))
                continue;
            foreach(var hp in Arg("-entryHp","3").Split(','))
            {
                entryHp=int.Parse(hp);
                yield return Fight(results,trace,boards);
            }
        }
        // Run passive controls after the scored fights so their animation timing stays independent.
        if(healthStudy && Arg("-controlSeeds","")!="")
        {
            foreach(var value in Arg("-controlSeeds","").Split(','))
            foreach(var policyName in new[]{"idle","fixed","evade"})
            foreach(var level in Arg("-maps","33").Split(','))
            foreach(var hp in Arg("-entryHp","3").Split(','))
            {
                stage=level[0]-'0'; map=level[1]-'0';
                seed=int.Parse(value);
                policy=policyName;
                entryHp=int.Parse(hp);
                yield return Fight(results,trace,boards);
            }
        }
        if(checkGolem) yield return CheckGaps();
        Debug.Log("[Balance] complete");
        EditorApplication.Exit(errors==0?0:1);
    }
}
#endif
