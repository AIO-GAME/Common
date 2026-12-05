# 算法工具

`HashDigest` 为 MD5、SHA-1、SHA-256、SHA-384 和 SHA-512 提供统一的字节数组、文本、流和文件摘要接口，默认算法为 SHA-256。文本默认使用 UTF-8 且不附加 BOM；十六进制结果为小写且无分隔符。流从当前位置读到末尾，不关闭或复位调用方的流。原始摘要使用 `Compute`、`ComputeText`、`ComputeStream` 和 `ComputeFile`，相应的 `*Hex` 方法返回十六进制字符串。

```csharp
string md5 = HashDigest.ComputeTextHex("hello", DigestAlgorithm.Md5);
string sha256 = HashDigest.ComputeFileHex("data.bin");
```

MD5 和 SHA-1 仅适用于旧系统兼容或非安全校验，不适合需要抗碰撞的安全场景。摘要不是加密，也不能单独用于消息认证或密码存储；认证应使用 HMAC，密码存储应使用专门的密码哈希算法。

`StrategyCache<TKey, TValue>` 是独立的固定容量缓存，保留原有 `LruCache` 供现有代码使用。`Fifo` 按插入时间淘汰，更新已有键不改变插入顺序；`Lru` 淘汰最久未访问的条目；`Lfu` 按访问次数淘汰，同频率按最久未访问淘汰。成功读取和更新会刷新 LRU 的访问顺序。LFU 新条目的访问次数为 1，成功读取和更新各算一次访问，移除或过期后再次插入重新计数。

```csharp
var cache = new StrategyCache<string, int>(100, CacheEvictionStrategy.Lfu);
cache.Set("score", 42, TimeSpan.FromMinutes(5));
if (cache.TryGetValue("score", out var score)) { /* 使用 score */ }
```

TTL 可省略（永不过期），否则必须为正；每次写入重置到期时间。读取按需清除对应过期条目，写入和读取 `Count` 时清除所有过期条目。`clock` 可注入时间源用于测试。缓存非线程安全；写入、`Count` 和 LFU 淘汰最坏需遍历缓存，不适合未经测量的大容量热路径。

`ContinuousOptimization` 提供模拟退火、粒子群和实数遗传算法。三者在每个维度的有限上下界内搜索，使目标函数最小化，并返回坐标副本、最佳值和目标函数调用次数。目标函数必须返回有限值；种子固定时使用相同输入可复现。它们属于启发式方法，不保证找到全局最优；退火的温度与目标函数的数值尺度有关。

```csharp
var result = ContinuousOptimization.ParticleSwarm(
    x => (x[0] - 2) * (x[0] - 2),
    new[] { -10.0 }, new[] { 10.0 }, particles: 30, iterations: 100, seed: 42);
double bestX = result.Position[0];
```

输入维度必须相同且非零，各维上下界必须为有限数且下界小于上界，区间宽度最多为 `double.MaxValue / 8`。迭代数、粒子数必须为正；遗传算法种群至少为 2。遗传算法每代保留一个精英个体，不重新计算其目标值。优化过程同步执行，目标函数应当是稳定的；对传入数组的修改不会改变搜索内部状态。
