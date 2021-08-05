using System;
using System.Collections.Generic;

namespace WindowsAudioSource.Test.Helpers
{
    /// <summary>
    /// An <see cref="EqualityComparer{T}"/> that allows providing the functions used for equality comparison and getting the hash code.
    /// </summary>
    /// <typeparam name="T">Type of objects to be compared.</typeparam>
    public class LambdaEqualityComparer<T> : EqualityComparer<T>
    {
        private readonly Func<T, T, bool> _equalsExpression;
        private readonly Func<T, int> _getHashCodeExpression;

        /// <summary>
        /// Instantiates a new <see cref="LambdaEqualityComparer{T}"/> with the specified expressions for equality
        /// comparison and getting the hash code, or default expressions if either value is null.
        /// </summary>
        /// <param name="equalsExpression">Expression to use for comparing object equality.</param>
        /// <param name="getHashCodeExpression">Expression to use to get the hashcode of an object.</param>
        public LambdaEqualityComparer(Func<T, T, bool> equalsExpression, Func<T, int> getHashCodeExpression) : base()
        {
            _equalsExpression = equalsExpression ?? ((T x, T y) => object.Equals(x, y));
            _getHashCodeExpression = getHashCodeExpression ?? ((T value) => value.GetHashCode());
        }

        /// <summary>
        /// Instantiates a new <see cref="LambdaEqualityComparer{T}"/> with the specified expression for equality
        /// comparison and a default expression for getting the hash code.
        /// </summary>
        /// <param name="equalsExpression">Expression to use for comparing object equality.</param>
        public LambdaEqualityComparer(Func<T, T, bool> equalsExpression) : this(equalsExpression, null)
        {
        }

        /// <summary>
        /// Compares the two given objects for equality using the equals expression this instance was instantiated with.
        /// </summary>
        /// <param name="objA">First object to compare.</param>
        /// <param name="objB">Second object to compare.</param>
        /// <returns>True if the objects are equal; otherwise, false.</returns>
        public override bool Equals(T objA, T objB) => _equalsExpression(objA, objB);

        /// <summary>
        /// Gets a hashcode for the given object using the get hash code expression this instance was instantiated with.
        /// </summary>
        /// <param name="obj">Object to get the hash code for.</param>
        /// <returns>A hash code for the given object.</returns>
        public override int GetHashCode(T obj) => _getHashCodeExpression(obj);
    }
}
