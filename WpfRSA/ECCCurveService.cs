using System;
using System.Numerics;

namespace WpfRSA
{
    /// <summary>
    /// Provides services for working with elliptic curves
    /// </summary>
    public class ECCCurveService
    {
        private EllipticCurveParameters currentCurve;
        private bool useCustomParameters = false;

        // Event for logging operations
        public event EventHandler<string> LogOperation;

        /// <summary>
        /// Initializes a new instance of the ECCCurveService class.
        /// </summary>
        public ECCCurveService()
        {
            // Default to NIST P-256 curve
            currentCurve = StandardCurves.GetCurve("NIST P-256");
            Log($"Initialized with default curve: {currentCurve.Name}");
        }

        /// <summary>
        /// Gets or sets the selected curve name.
        /// </summary>
        public string SelectedCurveName
        {
            get { return currentCurve.Name; }
            set
            {
                if (value != "Custom Curve")
                {
                    EllipticCurveParameters curve = StandardCurves.GetCurve(value);
                    if (curve != null)
                    {
                        currentCurve = curve;
                        useCustomParameters = false;
                        Log($"Selected ECC curve: {value}");
                        LogCurveParameters();
                    }
                    else
                    {
                        Log($"Unknown curve: {value}, defaulting to NIST P-256");
                        currentCurve = StandardCurves.GetCurve("NIST P-256");
                    }
                }
                else if (value == "Custom Curve" && !useCustomParameters)
                {
                    // If selecting Custom Curve for first time, initialize with default custom parameters
                    currentCurve = StandardCurves.GetCurve("Custom Curve");
                }
            }
        }

        /// <summary>
        /// Gets or sets parameter a in the curve equation y² = x³ + ax + b (mod p)
        /// </summary>
        public BigInteger CurveParameterA
        {
            get { return currentCurve.A; }
            set
            {
                // Create a new custom curve with updated 'a' parameter
                currentCurve = StandardCurves.CreateCustomCurve(
                    value,
                    currentCurve.B,
                    currentCurve.P,
                    currentCurve.Gx,
                    currentCurve.Gy,
                    currentCurve.N,
                    currentCurve.H);

                useCustomParameters = true;
                Log($"Set custom curve parameter a = {value}");
            }
        }

        /// <summary>
        /// Gets or sets parameter b in the curve equation y² = x³ + ax + b (mod p)
        /// </summary>
        public BigInteger CurveParameterB
        {
            get { return currentCurve.B; }
            set
            {
                // Create a new custom curve with updated 'b' parameter
                currentCurve = StandardCurves.CreateCustomCurve(
                    currentCurve.A,
                    value,
                    currentCurve.P,
                    currentCurve.Gx,
                    currentCurve.Gy,
                    currentCurve.N,
                    currentCurve.H);

                useCustomParameters = true;
                Log($"Set custom curve parameter b = {value}");
            }
        }

        /// <summary>
        /// Gets or sets parameter p (prime modulus) in the curve equation y² = x³ + ax + b (mod p)
        /// </summary>
        public BigInteger CurveParameterP
        {
            get { return currentCurve.P; }
            set
            {
                // Create a new custom curve with updated 'p' parameter
                currentCurve = StandardCurves.CreateCustomCurve(
                    currentCurve.A,
                    currentCurve.B,
                    value,
                    currentCurve.Gx,
                    currentCurve.Gy,
                    currentCurve.N,
                    currentCurve.H);

                useCustomParameters = true;
                Log($"Set custom curve parameter p = {value}");
            }
        }

        /// <summary>
        /// Sets custom curve parameters a, b, and p at once.
        /// </summary>
        /// <param name="a">Coefficient a in y² = x³ + ax + b (mod p)</param>
        /// <param name="b">Coefficient b in y² = x³ + ax + b (mod p)</param>
        /// <param name="p">Prime modulus p in y² = x³ + ax + b (mod p)</param>
        public void SetCustomCurveParameters(BigInteger a, BigInteger b, BigInteger p)
        {
            currentCurve = StandardCurves.CreateCustomCurve(a, b, p);
            useCustomParameters = true;
            Log($"Set custom curve parameters: a={a}, b={b}, p={p}");
        }

        /// <summary>
        /// Validates that the curve parameters satisfy the requirements for a secure elliptic curve.
        /// </summary>
        /// <returns>True if parameters are valid, false otherwise with reason in the out parameter.</returns>
        public bool ValidateCurveParameters(out string errorMessage)
        {
            return currentCurve.Validate(out errorMessage);
        }

        /// <summary>
        /// Gets the current curve parameters.
        /// </summary>
        public EllipticCurveParameters CurrentCurve => currentCurve;

        /// <summary>
        /// Gets the complete parameters for the current elliptic curve.
        /// </summary>
        /// <returns>A tuple containing all curve parameters: a, b, p, G, h, n</returns>
        public (BigInteger a, BigInteger b, BigInteger p, (string Gx, string Gy) G, int h, BigInteger n) GetFullCurveParameters()
        {
            return (
                currentCurve.A,
                currentCurve.B,
                currentCurve.P,
                (currentCurve.Gx, currentCurve.Gy),
                currentCurve.H,
                currentCurve.N
            );
        }

        /// <summary>
        /// Gets the equation for the current curve.
        /// </summary>
        /// <returns>The curve equation as a string.</returns>
        public string GetCurveEquation()
        {
            return currentCurve.Equation;
        }

        /// <summary>
        /// Gets the complete parameters (a, b, p) for the current elliptic curve.
        /// </summary>
        /// <returns>A tuple containing the actual curve parameters: a, b, and prime modulus p</returns>
        public (BigInteger a, BigInteger b, BigInteger p) GetCurveParameters()
        {
            return (currentCurve.A, currentCurve.B, currentCurve.P);
        }

        /// <summary>
        /// Gets a list of available curve names.
        /// </summary>
        /// <returns>An array of supported curve names.</returns>
        public string[] GetAvailableCurves()
        {
            return StandardCurves.GetAvailableCurveNames();
        }

        /// <summary>
        /// Gets the number of points on the curve for small finite fields.
        /// Only works for Basic Curve and Custom Curve.
        /// </summary>
        /// <returns>The number of points on the current curve, or -1 if curve is too large.</returns>
        public int GetCurvePointCount()
        {
            // Only count points for small curves
            if (currentCurve.Name != "Basic Curve" && currentCurve.Name != "Custom Curve")
            {
                return -1; // Too many points to count for standard curves
            }

            int count = 0;
            BigInteger p = currentCurve.P;

            // Check if P is small enough to cast to int
            if (p > int.MaxValue)
                return -1;

            int intP = (int)p;
            // For toy curves, A and B are guaranteed to fit in an int (validated by curve choice).
            // Cast through long first so a negative BigInteger (e.g. -3) survives correctly.
            int intA = (int)(long)currentCurve.A;
            int intB = (int)(long)currentCurve.B;

            // Add the point at infinity
            count++;

            // Count all points (x,y) where y² = x³ + ax + b (mod p)
            for (int x = 0; x < intP; x++)
            {
                int rhs = (int)((BigInteger.Pow(x, 3) + intA * x + intB) % intP);
                if (rhs < 0) rhs += intP;

                for (int y = 0; y < intP; y++)
                {
                    if ((y * y) % intP == rhs)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// Logs the current curve parameters for debugging and information.
        /// </summary>
        private void LogCurveParameters()
        {
            Log($"Curve parameters for {currentCurve.Name}:");
            Log($"  a = {currentCurve.A}");
            Log($"  b = {currentCurve.B}");
            Log($"  p = {FormatBigInteger(currentCurve.P)}");
            Log($"  G = ({FormatCoordinate(currentCurve.Gx)}, {FormatCoordinate(currentCurve.Gy)})");
            Log($"  h = {currentCurve.H}");
            Log($"  n = {FormatBigInteger(currentCurve.N)}");
        }

        /// <summary>
        /// Formats a BigInteger for display in logs
        /// </summary>
        private string FormatBigInteger(BigInteger value)
        {
            return value > 1000 ? $"~2^{Math.Log((double)value, 2):F0}" : value.ToString();
        }

        /// <summary>
        /// Formats coordinate strings for display in logs
        /// </summary>
        private string FormatCoordinate(string coordinate)
        {
            if (string.IsNullOrEmpty(coordinate))
                return "N/A";

            if (coordinate.Length <= 16)
                return coordinate;

            return coordinate.Substring(0, 8) + "...";
        }

        /// <summary>
        /// Logs an operation if a handler is registered.
        /// </summary>
        private void Log(string message)
        {
            LogOperation?.Invoke(this, message);
        }
    }
}