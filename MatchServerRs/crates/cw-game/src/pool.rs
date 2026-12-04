//! `Pool` (Pool.cs): a scene pool of reused items. The server's `server_weapon` (16 items) and `server_player` (32 items) pools of
//! `server_add` keep per-item state across users: `OnPoolDespawn` resets only some fields, so the next player that gets the item
//! sees the rest as the previous user left them, and an item never despawned still has its scene values.
//!
//! - `Spawn`: `Next` (the first inactive item in array order, only while at least 2 are free: `Balance > 1`), else `Expand`, then
//!   `Next` again.
//! - `Expand`: the array grows by 2; both new items are `Instantiate`d from the *last* free item in array order (its current state),
//!   then despawned (`OnPoolDespawn`). With no free item the C# logs "can't grow" and "PoolItem free is null" and throws.
//! - `Despawn`: `OnPoolDespawn`, `itemActive = false`.

#[derive(Clone, Debug)]
pub struct Pool<T: Clone> {
    pub name: &'static str,
    pub items: Vec<T>,
    pub active: Vec<bool>,
}

impl<T: Clone> Pool<T> {
    pub fn new(name: &'static str, items: Vec<T>) -> Self { let n = items.len(); Self { name, items, active: vec![false; n] } }
    /// `Balance`: the number of inactive items
    pub fn balance(&self) -> usize { self.active.iter().filter(|a| !**a).count() }

    fn next(&mut self) -> Option<usize> {
        if self.balance() > 1 {
            let i = self.active.iter().position(|a| !*a)?;
            self.active[i] = true;
            return Some(i);
        }
        None
    }

    /// `Spawn()`; `on_despawn` is the item's `OnPoolDespawn` (run on the items `Expand` adds). `Err` = the C# exception text.
    pub fn spawn(&mut self, on_despawn: impl Fn(&mut T)) -> Result<usize, String> {
        if let Some(i) = self.next() { return Ok(i); }
        self.expand(&on_despawn)?;
        self.next().ok_or_else(|| format!("Pool {}: no free item after Expand", self.name))
    }

    fn expand(&mut self, on_despawn: &impl Fn(&mut T)) -> Result<(), String> {
        // `autodespawn` is false for both server pools
        let free = (0..self.items.len()).rev().find(|&i| !self.active[i]);
        let Some(src) = free else { return Err(format!("Pool {} can't grow. (Balance is 0); PoolItem free is null", self.name)) };
        for _ in 0..2 {
            let mut c = self.items[src].clone();
            on_despawn(&mut c);
            self.items.push(c);
            self.active.push(false);
        }
        Ok(())
    }

    /// `Despawn(item)`
    pub fn despawn(&mut self, i: usize, on_despawn: impl Fn(&mut T)) {
        if let Some(it) = self.items.get_mut(i) { on_despawn(it); self.active[i] = false; }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn next_needs_two_free_and_expand_clones_the_last_free() {
        let mut p = Pool::new("t", vec![0, 1, 2]);
        assert_eq!(p.spawn(|_| {}), Ok(0));
        assert_eq!(p.spawn(|_| {}), Ok(1));
        // one free left: Expand clones item 2 twice (each despawned: +100), then Next takes item 2
        assert_eq!(p.spawn(|x| *x += 100), Ok(2));
        assert_eq!(p.items, vec![0, 1, 2, 102, 102]);
        p.despawn(0, |x| *x = -1);
        assert_eq!(p.spawn(|_| {}), Ok(0));
        assert_eq!(p.items[0], -1);
    }
}
