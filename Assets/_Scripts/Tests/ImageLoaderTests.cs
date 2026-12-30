using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using MtgPaiGow.Client;

namespace MtgPaiGow.Core.Tests
{
    public class ImageLoaderTests
    {
        private string _dir;

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "mtgpaigow-img-" + Guid.NewGuid());

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void Trim_DeletesThePicturesUsedLongestAgo()
        {
            Directory.CreateDirectory(_dir);
            for (int i = 0; i < 3; i++)
            {
                var path = Path.Combine(_dir, i + ".img");
                File.WriteAllBytes(path, new byte[100]);
                File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1 + i, 0, 0, 0, DateTimeKind.Utc));
            }

            ImageLoader.Trim(250, _dir);

            Assert.IsFalse(File.Exists(Path.Combine(_dir, "0.img")));
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "1.img")));
            Assert.IsTrue(File.Exists(Path.Combine(_dir, "2.img")));
        }

        // Web requests need Unity's main thread to progress, so these are coroutine tests:
        // blocking with .GetResult() here would deadlock.
        private static IEnumerator Wait(Task task)
        {
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) throw task.Exception.GetBaseException();
        }

        private string WriteSourceImage(string name)
        {
            Directory.CreateDirectory(_dir);
            var tex = new Texture2D(4, 4);
            var path = Path.Combine(_dir, name);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return "file://" + path;
        }

        [UnityTest]
        public IEnumerator SecondLoad_ComesFromDisk_EvenWhenSourceIsGone()
        {
            var url = WriteSourceImage("a.png");
            var cache = Path.Combine(_dir, "cache");

            var first = ImageLoader.LoadAsync(url, cache);
            yield return Wait(first);
            Assert.AreEqual(4, first.Result.width);
            Assert.AreEqual(1, Directory.GetFiles(cache).Length);

            File.Delete(new Uri(url).LocalPath); // the "server" disappears; only the cache is left
            var second = ImageLoader.LoadAsync(url, cache);
            yield return Wait(second);
            Assert.AreEqual(4, second.Result.width);

            UnityEngine.Object.DestroyImmediate(first.Result);
            UnityEngine.Object.DestroyImmediate(second.Result);
        }

        [UnityTest]
        public IEnumerator CorruptCacheFile_IsReplacedByAFreshDownload()
        {
            var url = WriteSourceImage("b.png");
            var cache = Path.Combine(_dir, "cache");
            var good = ImageLoader.LoadAsync(url, cache);
            yield return Wait(good);
            UnityEngine.Object.DestroyImmediate(good.Result);

            var cacheFile = Directory.GetFiles(cache)[0];
            File.WriteAllText(cacheFile, "not an image");

            var again = ImageLoader.LoadAsync(url, cache);
            yield return Wait(again);

            Assert.AreEqual(4, again.Result.width);
            Assert.AreNotEqual("not an image", File.ReadAllText(cacheFile)); // overwritten with the real image
            UnityEngine.Object.DestroyImmediate(again.Result);
        }

        [UnityTest]
        public IEnumerator NotAnImage_IsNotCached_AndThrows()
        {
            Directory.CreateDirectory(_dir);
            var textFile = Path.Combine(_dir, "c.txt");
            File.WriteAllText(textFile, "just text");
            var cache = Path.Combine(_dir, "cache");

            var task = ImageLoader.LoadAsync("file://" + textFile, cache);
            while (!task.IsCompleted) yield return null;

            Assert.IsTrue(task.IsFaulted);
            Assert.IsFalse(Directory.Exists(cache) && Directory.GetFiles(cache).Length > 0);
        }
    }
}
