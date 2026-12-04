//! `JSON.ReadWrite` (Game/Assembly-CSharp/JSON.cs) and `ArrayUtility.AdjustArray*` (ArrayUtility.cs) over the `jsonfx` value
//! tree: one function per C# overload, with the same casts. Each `ReadWrite` catches its own exceptions and logs them
//! (`Console.exception(new Exception("Object Name: " + name, inner))`), keeping the field unchanged; `dict.Add` of a key that is
//! already there is an `ArgumentException` caught the same way.
use crate::jsonfx::{self, ArrT, Dict, Jv};

/// `Convertible`: `Convert(dict, isWrite)`. `Err` is an exception that leaves `Convert` (not caught inside it).
pub trait Convertible: Default {
    fn convert(&mut self, d: &mut Dict, cv: &mut Cv) -> Result<(), String>;
}

/// the state a `Convert` runs with: the direction, the exception log, and what the C# reads from statics
pub struct Cv<'a> {
    pub write: bool,
    pub log: Vec<String>,
    pub ctx: &'a crate::userinfo::ConvCtx<'a>,
}

impl<'a> Cv<'a> {
    pub fn new(write: bool, ctx: &'a crate::userinfo::ConvCtx<'a>) -> Self { Self { write, log: Vec::new(), ctx } }
    fn exc(&mut self, name: &str, e: &str) { self.log.push(format!("Object Name: {name} ({e})")); }
    /// `dict.Add(name, v)`
    fn add(&mut self, d: &mut Dict, name: &str, v: Jv) {
        if d.contains_key(name) { self.exc(name, "ArgumentException: An item with the same key has already been added."); return; }
        d.insert(name.to_string(), v);
    }

    /// `ReadWrite(dict, name, ref bool)`: `(bool)value`
    pub fn bool(&mut self, d: &mut Dict, name: &str, v: &mut bool) {
        if self.write { self.add(d, name, Jv::Bool(*v)); return; }
        match d.get(name) { None => {} Some(Jv::Bool(b)) => *v = *b, Some(_) => self.exc(name, "InvalidCastException") }
    }
    /// `ReadWrite(dict, name, ref int)`: `Convert.ToInt32(value)`
    pub fn int(&mut self, d: &mut Dict, name: &str, v: &mut i32) {
        if self.write { self.add(d, name, Jv::Int(*v)); return; }
        if let Some(x) = d.get(name) { match jsonfx::convert_to_int32(x) { Ok(n) => *v = n, Err(e) => self.exc(name, &e) } }
    }
    /// `ReadWrite(dict, name, ref Int)` (the obscured `Int` class): `(int)value`, an unboxing cast (only a boxed `int` passes)
    pub fn int_cls(&mut self, d: &mut Dict, name: &str, v: &mut i32) {
        if self.write { self.add(d, name, Jv::Int(*v)); return; }
        match d.get(name) { None => {} Some(Jv::Int(n)) => *v = *n, Some(_) => self.exc(name, "InvalidCastException") }
    }
    /// `ReadWrite(dict, name, ref float)` / `ref Float`: written as `(double)obj`, read with `Convert.ToSingle(value)`
    pub fn float(&mut self, d: &mut Dict, name: &str, v: &mut f32) {
        if self.write { self.add(d, name, Jv::Double(*v as f64)); return; }
        if let Some(x) = d.get(name) { match jsonfx::convert_to_single(x) { Ok(n) => *v = n, Err(e) => self.exc(name, &e) } }
    }
    /// `ReadWrite(dict, name, ref string)`: `(string)value`, null -> `string.Empty`
    pub fn string(&mut self, d: &mut Dict, name: &str, v: &mut String) {
        if self.write { self.add(d, name, Jv::Str(v.clone())); return; }
        match d.get(name) { None => {} Some(Jv::Str(s)) => *v = s.clone(), Some(Jv::Null) => v.clear(), Some(_) => self.exc(name, "InvalidCastException") }
    }
    /// a nullable `string` field (`ReadWrite(ref string)` on a field that starts null): `None` is written as null
    pub fn string_opt(&mut self, d: &mut Dict, name: &str, v: &mut Option<String>) {
        if self.write { self.add(d, name, v.clone().map(Jv::Str).unwrap_or(Jv::Null)); return; }
        match d.get(name) { None => {} Some(Jv::Str(s)) => *v = Some(s.clone()), Some(Jv::Null) => *v = Some(String::new()), Some(_) => self.exc(name, "InvalidCastException") }
    }
    /// `ReadWriteEnum(dict, name, ref T)`: written as `(int)`, read with `Enum.Parse(typeof(T), value.ToString())`
    pub fn enum_(&mut self, d: &mut Dict, name: &str, v: &mut i32, parse: fn(&str) -> Option<i32>) {
        if self.write { self.add(d, name, Jv::Int(*v)); return; }
        if let Some(x) = d.get(name) {
            match parse(&jsonfx::to_string(x)) { Some(n) => *v = n, None => self.exc(name, "ArgumentException: Requested value was not found.") }
        }
    }
    /// `ReadWrite(dict, name, ref int[])`: read when present and not an empty `object[]`; `(int[])value` then `AdjustArray`
    pub fn int_arr(&mut self, d: &mut Dict, name: &str, v: &mut Option<Vec<i32>>) {
        if self.write { self.add(d, name, v.as_ref().map(|a| Jv::int_array(a)).unwrap_or(Jv::Null)); return; }
        let Some(x) = d.get(name) else { return };
        if let Jv::Arr(ArrT::Object, items) = x { if items.is_empty() { return; } }
        match x {
            Jv::Arr(ArrT::Int, items) => { let c: Vec<i32> = items.iter().map(|i| if let Jv::Int(n) = i { *n } else { 0 }).collect(); adjust_struct(v, &c); }
            // `(int[])null` passes the cast; AdjustArray then reads `copy.Length`: NullReferenceException
            Jv::Null => self.exc(name, "NullReferenceException"),
            _ => self.exc(name, "InvalidCastException"),
        }
    }
    /// `ReadWrite(dict, name, ref bool[])`: read when `JSON.IsValid(value)` (not null, not an `object[]`)
    pub fn bool_arr(&mut self, d: &mut Dict, name: &str, v: &mut Option<Vec<bool>>) {
        if self.write { self.add(d, name, v.as_ref().map(|a| Jv::bool_array(a)).unwrap_or(Jv::Null)); return; }
        let Some(x) = d.get(name) else { return };
        match x {
            Jv::Null | Jv::Arr(ArrT::Object, _) => {}
            Jv::Arr(ArrT::Bool, items) => { let c: Vec<bool> = items.iter().map(|i| matches!(i, Jv::Bool(true))).collect(); adjust_struct(v, &c); }
            _ => self.exc(name, "InvalidCastException"),
        }
    }
    /// `ReadWrite<T>(dict, name, ref T)` for a `Convertible`: written when not null; read: `obj ?? new T()`, `Read((Dictionary)value)`
    pub fn obj<T: Convertible>(&mut self, d: &mut Dict, name: &str, v: &mut Option<T>) {
        if self.write {
            let Some(o) = v.as_mut() else { return };
            let mut sub = Dict::new();
            match o.convert(&mut sub, self) { Ok(()) => self.add(d, name, Jv::Obj(sub)), Err(e) => self.exc(name, &e) }
            return;
        }
        let Some(x) = d.get(name) else { return };
        let o = v.get_or_insert_with(T::default);
        match x {
            Jv::Obj(sub) => { let mut sub = sub.clone(); if let Err(e) = o.convert(&mut sub, self) { self.exc(name, &e); } }
            // `(Dictionary)null`, then `Read(null)`: the Convert's first `dict.TryGetValue` throws
            Jv::Null => self.exc(name, "NullReferenceException"),
            _ => self.exc(name, "InvalidCastException"),
        }
    }
    /// `ReadWrite<T>(dict, name, ref T[])` for `Convertible` items: written when the array is not null (a null item is a
    /// NullReferenceException: nothing is added); read like `int[]` with `(Dictionary<string, object>[])value`
    pub fn obj_arr<T: Convertible>(&mut self, d: &mut Dict, name: &str, v: &mut Option<Vec<Option<T>>>) {
        if self.write {
            let Some(arr) = v.as_mut() else { return };
            let mut out = Vec::with_capacity(arr.len());
            for it in arr.iter_mut() {
                let Some(o) = it.as_mut() else { self.exc(name, "NullReferenceException"); return };
                let mut sub = Dict::new();
                if let Err(e) = o.convert(&mut sub, self) { self.exc(name, &e); return; }
                out.push(sub);
            }
            self.add(d, name, Jv::dict_array(out));
            return;
        }
        let Some(x) = d.get(name) else { return };
        if let Jv::Arr(ArrT::Object, items) = x { if items.is_empty() { return; } }
        let dicts: Vec<Dict> = match x {
            Jv::Arr(ArrT::Dict, items) => items.iter().map(|i| i.as_dict().cloned().unwrap_or_default()).collect(),
            Jv::Null => { self.exc(name, "NullReferenceException"); return; }
            _ => { self.exc(name, "InvalidCastException"); return; }
        };
        if let Err(e) = adjust_conv(v, dicts, self) { self.exc(name, &e); }
    }
}

/// `ArrayUtility.AdjustArray<T>(ref T[], T[]) where T : struct` (and the `bool[]` / `int[]` uses): null takes the copy; another
/// length grows/shrinks to `Max` of both, copying the source and padding with `default`; the same length copies item by item
pub fn adjust_struct<T: Clone + Default>(arr: &mut Option<Vec<T>>, copy: &[T]) {
    match arr {
        None => *arr = Some(copy.to_vec()),
        Some(a) if a.len() != copy.len() => {
            let n = a.len().max(copy.len());
            *a = (0..n).map(|i| copy.get(i).cloned().unwrap_or_default()).collect();
        }
        Some(a) => a.clone_from_slice(copy),
    }
}

/// `ArrayUtility.AdjustArray<T>(ref T[], Dictionary<string, object>[]) where T : Convertible`
fn adjust_conv<T: Convertible>(arr: &mut Option<Vec<Option<T>>>, dicts: Vec<Dict>, cv: &mut Cv) -> Result<(), String> {
    match arr {
        None => {
            let mut out = Vec::new();
            for mut d in dicts { let mut t = T::default(); t.convert(&mut d, cv)?; out.push(Some(t)); }
            *arr = Some(out);
        }
        Some(a) if a.len() != dicts.len() => {
            let n = a.len().max(dicts.len());
            let mut old: Vec<Option<T>> = std::mem::take(a);
            let mut out: Vec<Option<T>> = Vec::with_capacity(n);
            for j in 0..n {
                let mut t = old.get_mut(j).and_then(|o| o.take()).unwrap_or_default();
                if let Some(d) = dicts.get(j) { let mut d = d.clone(); t.convert(&mut d, cv)?; }
                out.push(Some(t));
            }
            *a = out;
        }
        Some(a) => {
            for (k, mut d) in dicts.into_iter().enumerate() {
                let t = a[k].get_or_insert_with(T::default);
                t.convert(&mut d, cv)?;
            }
        }
    }
    Ok(())
}

/// `ArrayUtility.AdjustArraySize<T>(ref T[], Length)`: null or another length becomes a new array (items copied, the rest
/// `default(T)`: null for the classes)
pub fn adjust_size<T>(arr: &mut Option<Vec<Option<T>>>, len: usize) {
    match arr {
        None => *arr = Some((0..len).map(|_| None).collect()),
        Some(a) if a.len() != len => { a.truncate(len); while a.len() < len { a.push(None); } }
        _ => {}
    }
}
/// `AdjustArraySize` of a value-type array
pub fn adjust_size_struct<T: Default + Clone>(arr: &mut Option<Vec<T>>, len: usize) {
    match arr {
        None => *arr = Some(vec![T::default(); len]),
        Some(a) if a.len() != len => { a.truncate(len); a.resize(len, T::default()); }
        _ => {}
    }
}
