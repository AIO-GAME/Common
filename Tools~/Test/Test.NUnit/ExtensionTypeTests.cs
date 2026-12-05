using System;
using System.Collections.Generic;
using AIO;
using NUnit.Framework;

namespace ALL.Test
{
    [TestFixture]
    public class ExtensionTypeTests
    {
        private sealed class WithConstructor<T> where T : new() { }
        private sealed class ArrayContainer<T> { }

        [Test]
        public void GenericConstructorConstraintAcceptsValueTypes()
        {
            var parameter = typeof(WithConstructor<>).GetGenericArguments()[0];
            Assert.IsTrue(parameter.IsMakeGenericTypeVia(typeof(int)));
            Assert.IsFalse(parameter.IsMakeGenericTypeVia(typeof(string)));
        }

        [Test]
        public void GenericArrayResolutionPreservesVectorAndMultidimensionalShape()
        {
            var parameter = typeof(ArrayContainer<>).GetGenericArguments()[0];
            Assert.AreEqual(typeof(int[]), parameter.MakeArrayType().MakeGenericTypeVia(typeof(int[]), new Dictionary<Type, Type>()));
            Assert.AreEqual(typeof(int[,]), parameter.MakeArrayType(2).MakeGenericTypeVia(typeof(int[,]), new Dictionary<Type, Type>()));
        }
    }
}
