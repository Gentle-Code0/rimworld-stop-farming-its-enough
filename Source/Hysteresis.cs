namespace StopFarmingItsEnough
{
    public static class Hysteresis
    {
        /// <summary>Stock exactly at either boundary retains the previous state.</summary>
        public static bool Next(bool paused, int stock, int lower, int upper)
        {
            if (stock > upper) return true;
            if (stock < lower) return false;
            return paused;
        }

        /// <summary>A zero lower limit is valid, but nonnegative stock can never fall below it.</summary>
        public static bool Valid(int lower, int upper)
        {
            return lower >= 0 && upper > lower;
        }
    }
}

