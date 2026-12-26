// ────── ╔╗
// ╔═╦╦═╦╦╬╣ Extensions.cs
// ║║║║╬║╔╣║ Various extension methods for common system types
// ╚╩═╩═╩╝╚╝ ───────────────────────────────────────────────────────────────────────────────────────
using System.IO.Compression;
using static System.Math;
namespace Nori;

#region class Extensions ---------------------------------------------------------------------------
/// <summary>Extension functions on various standard types</summary>
public static class Extensions {
   /// <summary>Add multiple elements into a list easily</summary>
   public static void AddM<T> (this List<T> list, params ReadOnlySpan<T> elems) => list.AddRange (elems);

   /// <summary>Interpolates using a given lie f between two doubles a and b</summary>
   public static double Along (this double f, double a, double b) => a + (b - a) * f;
   /// <summary>Interpolates using the given lie f between two floats a and b</summary>
   public static float Along (this float f, float a, float b) => a + (b - a) * f;
   /// <summary>Interpolates using a given lie f within a given Bound1</summary>
   public static double Along (this double f, Bound1 b) => b.Min + b.Length * f;
   /// <summary>Interpolates using a given lie f within a given Bound1D</summary>
   public static double Along (this double f, Bound1D b) => b.Min + b.Length * f;
   /// <summary>Interpolates using a given lie f between two Point2 a and b</summary>
   public static Point2 Along (this double f, Point2 a, Point2 b)
      => new (f.Along (a.X, b.X), f.Along (a.Y, b.Y));
   /// <summary>Interpolates using a given lie f between two Point3 a and b</summary>
   public static Point3 Along (this double f, Point3 a, Point3 b)
      => new (f.Along (a.X, b.X), f.Along (a.Y, b.Y), f.Along (a.Z, b.Z));
   /// <summary>Interpolates using a given lie between two Point3f a and b</summary>
   public static Point3f Along (this double f, Point3f a, Point3f b)
      => new (f.Along (a.X, b.X), f.Along (a.Y, b.Y), f.Along (a.Z, b.Z));

   /// <summary>Like AppendLine, but always uses '\n' on all platforms</summary>
   public static StringBuilder AppendNL (this StringBuilder sb, string? s)
      => sb.Append (s).Append ('\n');
   /// <summary>Like AppendLine, but always uses '\n' on all platforms</summary>
   public static StringBuilder AppendNL (this StringBuilder sb)
      => sb.Append ('\n');

   /// <summary>Gets the underlying T array for an immutablearray</summary>
   public static T[] AsArray<T> (this ImmutableArray<T> iarray)
      => ImmutableCollectionsMarshal.AsArray (iarray)!;

   /// <summary>Create an ImmutableArray view over an array (no copying)</summary>
   public static ImmutableArray<T> AsIArray<T> (this T[] array)
      => ImmutableCollectionsMarshal.AsImmutableArray (array);

   /// <summary>Gets a Span&lt;T&gt; view over the data in a list</summary>
   /// Note that you should not add or remove items from the list while the Span is being used.
   public static ReadOnlySpan<T> AsSpan<T> (this List<T> list) => CollectionsMarshal.AsSpan (list);

   /// <summary>How many bytes to encode each pixel, with a given DIBitmap format</summary>
   public static int BytesPerPixel (this DIBitmap.EFormat fmt) =>
      fmt switch {
         DIBitmap.EFormat.RGB8 => 3,
         DIBitmap.EFormat.Gray8 => 1,
         DIBitmap.EFormat.RGBA8 => 4,
         _ => throw new BadCaseException (fmt)
      };

   /// <summary>Clamps the given double to lie within min..max (inclusive)</summary>
   public static double Clamp (this double a, double min, double max) => a < min ? min : (a > max ? max : a);
   /// <summary>Clamps the given double to the range 0..1</summary>
   public static double Clamp (this double a) => a < 0 ? 0 : (a > 1 ? 1 : a);
   /// <summary>Clamps the given float to lie within min..max (inclusive)</summary>
   public static float Clamp (this float a, float min, float max) => a < min ? min : (a > max ? max : a);
   /// <summary>Clamps the given float to the range 0..1</summary>
   public static float Clamp (this float a) => a < 0 ? 0 : (a > 1 ? 1 : a);
   /// <summary>Clamps a given integer to lie within min..max (inclusive)</summary>
   public static int Clamp (this int a, int min, int max) => a < min ? min : (a > max ? max : a);

   /// <summary>Get the description</summary>
   public static string Description (this Exception e) => $"{Lib.NiceName (e.GetType ())}: {e.Message}";

   /// <summary>Convert an angle from degrees to radians</summary>
   public static double D2R (this double f) => f * RadiansPerDegree;
   /// <summary>Convert an angle from degrees to radians</summary>
   public static double D2R (this int n) => n * RadiansPerDegree;
   const double RadiansPerDegree = PI / 180;

   /// <summary>Compare two doubles for equality to within 1e-6</summary>
   public static bool EQ (this double a, double b) => Abs (a - b) < 1e-6;
   /// <summary>Compare two doubles for equality with the given epsilon</summary>
   public static bool EQ (this double a, double b, double epsilon) => Abs (a - b) < epsilon;
   /// <summary>Compare two floats for equality to within 1e-5</summary>
   public static bool EQ (this float a, double b) => Abs (a - b) < 1e-5;
   /// <summary>Compare two floats for equality with the given epsilon</summary>
   public static bool EQ (this float a, double b, double epsilon) => Abs (a - b) < epsilon;
   /// <summary>Compare two halfs for equality to within 1e-4</summary>
   public static bool EQ (this Half a, Half b) => Abs ((float)a - (float)b) < 1e-3;

   /// <summary>Returns all elements of a sequence _except_ those that match the specified predicate</summary>
   public static IEnumerable<T> Except<T> (this IEnumerable<T> sequence, Predicate<T> excluder) {
      foreach (var elem in sequence)
         if (!excluder (elem)) yield return elem;
   }

   /// <summary>Performs an action on each element of a sequence</summary>
   public static void ForEach<T> (this IEnumerable<T> seq, Action<T> action) {
      foreach (var elem in seq) action (elem);
   }

   /// <summary>Gets the lie of f along the interval a..b</summary>
   public static double GetLieOn (this double f, double a, double b) => (f - a) / (b - a);
   /// <summary>Gets the lie of f along the interval a..b</summary>
   public static float GetLieOn (this float f, float a, float b) => (f - a) / (b - a);

   /// <summary>Gets a value from a dictionary, or adds a new one (synthesized by the maker function)</summary>
   public static U Get<T, U> (this IDictionary<T, U> dict, T key, Func<T, U> maker) {
      if (!dict.TryGetValue (key, out var value))
         dict[key] = value = maker (key);
      return value;
   }

   /// <summary>Checks if a member (type / method / property / field) has the given custom attribute attached</summary>
   public static bool HasAttribute<T> (this MemberInfo mi) where T : Attribute => mi.GetCustomAttribute<T> () != null;

   /// <summary>Returns true if a string is null, empty or whitespace</summary>
   public static bool IsBlank ([NotNullWhen (false)] this string? s) => string.IsNullOrWhiteSpace (s);

   /// <summary>Finds the index of a char in a span-of-byte (convenience routine)</summary>
   public static int IndexOf (this ReadOnlySpan<byte> span, char ch) => span.IndexOf ((byte)ch);

   /// <summary>Checks if a float is NaN</summary>
   public static bool IsNaN (this float a) => float.IsNaN (a);

   /// <summary>Is this an odd integer?</summary>
   public static bool IsOdd (this int n) => n % 2 != 0;
   /// <summary>Is this an even integer?</summary>
   public static bool IsEven (this int n) => n % 2 == 0;

   /// <summary>Checks if a given double is zero to within 1e-6</summary>
   public static bool IsZero (this double a) => Abs (a) < 1e-6;
   /// <summary>Checks if a given double is zero (to within the given threshold)</summary>
   public static bool IsZero (this double a, double threshold) => Abs (a) < threshold;
   /// <summary>Checks if a given float is zero to within 1e-5</summary>
   public static bool IsZero (this float a) => Abs (a) < 1e-5;

   /// <summary>Returns the index of the element that returns the highest value</summary>
   public static int MaxIndexBy<T> (this IEnumerable<T> seq, Func<T, double> func)
      => seq.MinIndexBy (a => -func (a));

   /// <summary>Computes the index of the 'minimum' value in a sequence (or -1 if the sequence is empty)</summary>
   public static int MinIndex<T> (this IReadOnlyList<T> seq) where T : IComparable {
      if (seq.Count == 0) return -1;
      int index = 0; T minimum = seq[0];
      for (int i = 1; i < seq.Count; i++)
         if (seq[i].CompareTo (minimum) < 0)
            (index, minimum) = (i, seq[i]);
      return index;
   }

   // Returns the index of the element that returns the lowest value after being passed
   // through the evaluator function func. If the sequence is empty, this returns -1
   public static int MinIndexBy<T> (this IEnumerable<T> seq, Func<T, double> func) {
      double min = double.MaxValue; int minIdx = -1, i = -1;
      foreach (var elem in seq) {
         double dist = func.Invoke (elem); i++;
         if (dist < min) (min, minIdx) = (dist, i);
      }
      return minIdx;
   }

   /// <summary>Returns a random bool</summary>
   public static bool NextBool (this Random r) => r.Next (10000) < 5000;

   /// <summary>Returns true if NONE of the elements in the sequence match the given predicate</summary>
   public static bool None<T> (this IEnumerable<T> seq, Predicate<T> pred) {
      foreach (var elem in seq) if (pred (elem)) return false;
      return true;
   }

   /// <summary>Returns the non-null elements from a sequence</summary>
   public static IEnumerable<T> NonNull<T> (this IEnumerable<T?> seq) where T: class {
      foreach (var elem in seq)
         if (elem != null) yield return elem;
   }

   /// <summary>Given a sequence, returns a 'numbered' version where each item is tagged with an ordinal (starting from 0)</summary>
   public static IEnumerable<(int No, T Data)> Numbered<T> (this IEnumerable<T> seq) {
      int c = 0;
      foreach (var elem in seq) yield return (c++, elem);
   }

   /// <summary>Opens a specified stream from a ZIP archive, throws an exception if not found</summary>
   public static Stream Open (this ZipArchive zar, string name) {
      var entry = zar.GetEntry (name);
      return entry == null ? throw new Exception ($"Stream {name} not found in ZipArchive") : entry.Open ();
   }

   /// <summary>Convert an angle from radians to degrees</summary>
   public static double R2D (this double f) => f * DegreesPerRadian;
   const double DegreesPerRadian = 180 / PI;

   public static float R2D (this float f) => (float)(f * DegreesPerRadian);

   /// <summary>Returns a Half rounded off to 5 decimal places</summary>
   public static float R3 (this Half f) => MathF.Round ((float)f, 3);
   /// <summary>Returns a float rounded to 3 decimals</summary>
   public static float R3 (this float f) => MathF.Round (f, 3);
   /// <summary>Returns a float rounded off to 5 decimal places</summary>
   public static float R5 (this float f) => MathF.Round (f, 5);
   /// <summary>Returns a float rounded off to 6 decimal places</summary>
   public static float R6 (this float f) => MathF.Round (f, 6);
   /// <summary>Returns double rounded off to 3 decimal places</summary>
   /// This has special handling to avoid -0 from appearing 
   public static double R3 (this double f) { f = Math.Round (f, 3); return f == -0 ? 0 : f; }
   /// <summary>Returns double rounded off to 4 decimal places</summary>
   /// This has special handling to avoid -0 from appearing 
   public static double R4 (this double f) { f = Math.Round (f, 4); return f == -0 ? 0 : f; }
   /// <summary>Returns a double rounded off to 6 decimal places</summary>
   /// This has special handling to avoid -0 from appearing
   public static double R6 (this double f) { f = Math.Round (f, 6); return f == -0 ? 0 : f; }
   /// <summary>Returns a double rounded off to 9 decimal places</summary>
   public static double R9 (this double f) => Math.Round (f, 9);

   /// <summary>Rounds a double to the nearest integer value</summary>
   public static int RoundN (this double f) => (int)Math.Round (f);

   /// <summary>Reads all lines of text from the specified stream</summary>
   public static List<string> ReadAllLines (this Stream stm) {
      string? line;
      List<string> lines = [];
      using (var reader = new StreamReader (stm)) 
         while ((line = reader.ReadLine ()) != null) lines.Add (line);
      return lines;
   }

   /// <summary>Reads all the text from a specified stream</summary>
   public static string ReadAllText (this Stream stm) {
      using (var reader = new StreamReader (stm))
         return reader.ReadToEnd ();
   }

   /// <summary>Reads n bytes from the stream and returns a byte-array</summary>
   public static byte[] ReadBytes (this Stream stm, int n) {
      byte[] data = new byte[n]; stm.ReadExactly (data);
      return data;
   }

   /// <summary>Reads an integer from the stream</summary>
   public static unsafe int ReadInt32 (this Stream stm) {
      int n; stm.ReadExactly (new Span<byte> (&n, 4));
      return n;
   }

   /// <summary>Writes an integer to the stream</summary>
   public static unsafe Stream WriteInt32 (this Stream stm, int n) {
      stm.Write (new ReadOnlySpan<byte> (&n, 4));
      return stm; 
   }

   /// <summary>Reads a string from the stream (UTF8 format, prefixed by length)</summary>
   public static string? ReadString (this Stream stm) {
      int len = stm.ReadInt32 (); if (len == -1) return null;
      byte[] data = new byte[len];
      stm.ReadExactly (data);
      return Encoding.UTF8.GetString (data);
   }

   /// <summary>Writes an arbitary array of T to a stream</summary>
   public static Stream Write<T> (this Stream stm, ImmutableArray<T> data) where T : struct {
      stm.Write (MemoryMarshal.AsBytes (data.AsSpan ()));
      return stm; 
   }

   /// <summary>Writes an arbitrary List(T) to a stream</summary>
   public static Stream WriteList<T> (this Stream stm, List<T> data) where T : struct {
      stm.Write (MemoryMarshal.AsBytes (data.AsSpan ()));
      return stm; 
   }

   /// <summary>Writes a string to the stream (in UTF8 format), prefixed by a length</summary>
   public static Stream WriteString (this Stream stm, string? s) {
      if (s == null) stm.WriteInt32 (-1);
      else {
         var b = Encoding.UTF8.GetBytes (s);
         stm.WriteInt32 (b.Length); stm.Write (b);
      }
      return stm; 
   }

   /// <summary>Reads all the bytes from a stream in a Zip file</summary>
   public static byte[] ReadAllBytes (this ZipArchive zar, string name) {
      var entry = zar.GetEntry (name) ?? throw new Exception ($"Stream {name} not found in ZipArchive");
      using (var stm = zar.Open (name)) {
         byte[] data = new byte[entry.Length];
         stm.ReadExactly (data);
         return data;
      }
   }

   /// <summary>Read all lines of text from a specified stream in a ZIP archive</summary>
   public static List<string> ReadAllLines (this ZipArchive zar, string name) {
      using (var stm = zar.Open (name))
         return ReadAllLines (stm);
   }

   /// <summary>Read all text from a specified strream in a ZIP archive</summary>
   public static string ReadAllText (this ZipArchive zar, string name) {
      using (var stm = zar.Open (name))
         return ReadAllText (stm);
   }

   /// <summary>Removes the last element from a List (and returns it)</summary>
   public static T RemoveLast<T> (this List<T> list) {
      T elem = list[^1]; list.RemoveAt (list.Count - 1);
      return elem;
   }

   /// <summary>Removes all elements except the ones matching a particular condition</summary>
   public static void RemoveExcept<T> (this IList<T> list, Predicate<T> filter) {
      for (int i = list.Count - 1; i >= 0; i--)
         if (!filter (list[i])) list.RemoveAt (i);
   }

   /// <summary>Removes all elements matching a particular condition</summary>
   public static void RemoveIf<T> (this IList<T> list, Predicate<T> match) {
      for (int i = list.Count - 1; i >= 0; i--)
         if (match (list[i])) list.RemoveAt (i);
   }

   /// <summary>'Rolls' a list, treating it as a circular list, starting with element N</summary>
   /// The element N is returned first, then N+1 and so on, until we finish with
   /// the element N-1. Thus, [1,2,3,4,5].Roll (2) will return [3,4,5,1,2].
   /// You can also pass in a negative index, so [1,2,3,4,5].Roll (-1) will return
   /// [5,1,2,3,4]
   public static IEnumerable<T> Roll<T> (this IReadOnlyList<T> list, int n) {
      for (int i = 0, count = list.Count; i < count; i++)
         yield return list[(i + n).Wrap (count)];
   }

   /// <summary>Rounds a double to the given number of digits</summary>
   public static double Round (this double a, int digits) => Math.Round (a, digits);
   /// <summary>Rounds a float to the given number of digits</summary>
   public static double Round (this float a, int digits) => Math.Round (a, digits);

   /// <summary>Rounds the double to be a multiple of the given least count</summary>
   /// For example, <tt>13.532.Round(0.2)</tt> will return 13.6, since that is the closest multiple
   /// of 0.2 near 13.532.
   public static double Round (this double a, double leastcount) => leastcount * Math.Round (a / leastcount);
   /// <summary>Rounds a float to be a multiple of the given least-count</summary>
   public static float Round (this float a, float leastcount) => leastcount * (float)Math.Round (a / leastcount);

   /// <summary>Rounds up the given integer to the next multiple of the given chunk size</summary>
   public static int RoundUp (this int n, int chunk) => chunk * ((n + chunk - 1) / chunk);

   /// <summary>Returns a value from a dictionary, or default value (of appropriate type) if the key does not exist</summary>
   public static U? SafeGet<T, U> (this IReadOnlyDictionary<T, U> dict, T key)
      => dict.GetValueOrDefault (key);
   /// <summary>Returns a value from a dictionary, or a user-supplied fallback if the key is not present</summary>
   public static U SafeGet<T, U> (this IReadOnlyDictionary<T, U> dict, T key, U fallback)
      => dict.GetValueOrDefault (key, fallback);

   /// <summary>Returns a value from an list, or default value (of appropriate type) if the index is out of range</summary>
   public static T? SafeGet<T> (this IReadOnlyList<T> list, int n)
      => n >= 0 && n < list.Count ? list[n] : default;
   /// <summary>Returns a value from a ReadOnlySpan, or default value (of appropriate type) if the index is out of range</summary>
   public static T? SafeGet<T> (this ReadOnlySpan<T> span, int n)
      => n >= 0 && n < span.Length ? span[n] : default;
   /// <summary>Returns a value from am ImmutableArray(T) or a default value (of appropriate type) if the array is unitialized or index out of range</summary>
   public static T? SafeGet<T> (this ImmutableArray<T> array, int n) 
      => !array.IsDefault && n >= 0 && n < array.Length ? array[n] : default;

   /// <summary>Convert a double to a string, rounded to 6 decimal places (no trailing zeroes)</summary>
   /// This has special handling to avoid the annoying "-0"
   public static string S6 (this double f) {
      string s = Round (f, 6).ToString (CultureInfo.InvariantCulture);
      return s == "-0" ? "0" : s;
   }
   /// <summary>Convert a float a string, rounded to 5 decimal places (no trailing zeroes)</summary>
   /// This has special handling to prevent the annoying "-0"
   public static string S5 (this float f) {
      string s = Round (f, 5).ToString (CultureInfo.InvariantCulture);
      return s == "-0" ? "0" : s;
   }

   /// <summary>Swaps two elements from a list</summary>
   public static void Swap<T> (this List<T> list, int a, int b) {
      if (a == b) return;
      T tmp = list[a]; list[a] = list[b]; list[b] = tmp;
   }

   /// <summary>Splits a line read in from a CSV file</summary>
   /// In principle, this is pretty simple to split since a CSV file line contains just
   /// a set of strings separted by commas. However, some items in the line might be
   /// 'quoted' and commas inside quotes should be ignored.
   public static List<string> SplitCSV (this string s) {
      var words = new List<string> ();
      string word = ""; const char separator = ',';
      char state = 'B';    // 'Beginning'
      foreach (var ch in s) {
         switch (state) {
            case 'B':
               if (ch == '\'') state = 'S';                                    // In a 'string'
               else if (ch == '"') state = 's';                                // In a "string"
               else if (ch == separator) words.Add (word);
               else if (!char.IsWhiteSpace (ch)) { word += ch; state = 'W'; }  // 'In a word'
               break;
            case 's':
               if (ch == '"') state = 'W';
               else word += ch;
               break;
            case 'S':
               if (ch == '\'') state = 'W';
               else word += ch;
               break;
            case 'W':
               if (ch == separator) { words.Add (word); word = ""; state = 'B'; } else word += ch;
               break;
         }
      }
      words.Add (word);
      return words;
   }

   /// <summary>Converts an IEnumerable into a comma-separated list</summary>
   /// This takes each object out of the IEnumerable and prints it using it's ToString operator.
   /// It then returns all of them as a comma separated list. If any of the items has the separator
   /// appearing within it, it is quoted. If the quote character appears within any of the strings,
   /// the quote character is simply removed.
   public static string ToCSV<T> (this IEnumerable<T> collection, string separator = ",", string quote = "'") {
      bool iFirst = true;
      StringBuilder sb = new ();
      foreach (var obj in collection) {
         if (!iFirst) sb.Append (','); iFirst = false;
         string s = (obj?.ToString () ?? "").Replace (quote, "");
         if (s.Contains (separator)) s = $"{quote}{s}{quote}";
         sb.Append (s);
      }
      return sb.ToString ();
   }

   /// <summary>Creates an ImmutableArray from an array, without a copy</summary>
   /// The caller promises not to modify the underlying Array after passing it to this
   /// routine, otherwise the 'immutability' is not guaranteed
   [MethodImpl (MethodImplOptions.AggressiveInlining)]
   static public ImmutableArray<T> ToIArray<T> (this T[] array)
      => Unsafe.As<T[], ImmutableArray<T>> (ref array);

   /// <summary>Convert a string to an integer - if the conversion fails, this silently returns 0</summary>
   public static int ToInt (this string s) {
      if (int.TryParse (s, out int n)) return n;
      if (s.IsBlank ()) return 0;
      s = s.Trim ();
      if (char.IsDigit (s[0])) return int.Parse (new string ([.. s.TakeWhile (char.IsDigit)]));
      return 0;
   }

   /// <summary>Convert a C style char * pointer to a C# string</summary>
   public static string ToUTF8 (this nint ptr)
      => Marshal.PtrToStringUTF8 (ptr) ?? string.Empty;

   /// <summary>Wrap an integer to a range within 0..max-1</summary>
   public static int Wrap (this int n, int max) => (n + max) % max;
}
#endregion
